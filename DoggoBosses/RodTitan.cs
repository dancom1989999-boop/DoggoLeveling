// The Rod Reiss Titan: 130 metres of him, far too heavy to stand. The body is made from "Rod Reiss Titan" by Lightning McQueen productions (Sketchfab, licence CC BY 4.0), with fewer and
// evener triangles, new pictures, a new skeleton and moves made for this mod.
// He crawls. His nape lies 34 metres up behind his head and is reached over his back. It counts all the time, but not much while he is well.
// He is hot: the air at his face and under him burns you after a short warning. On his back it is only warm.
// Now and then he pushes himself up on both arms and shows his open front for 8 seconds. Hit it hard enough and his arms give way: he lies there and his nape counts in full.
// If nobody does, all of him comes down again. At the end he swells, glows, and bursts.
// The same numbers and messages as rod.c of the Quest version: change them only in both. The host moves him and counts. Every player's own game says whether he got that player.
using System;
using System.Collections.Generic;
using System.IO;
using AoQShared;
using Photon.Pun;
using UnityEngine;
using Raw = OVRInput.RawButton;
using Object = UnityEngine.Object;
using PunPlayer = Photon.Realtime.Player;

namespace DoggoLeveling
{
    internal static class Rod
    {
        internal const string Name = "Rod Reiss Titan", Stat = "rod", Credit = "Rod Reiss Titan: made from \"Rod Reiss Titan\" by Lightning McQueen productions on Sketchfab, licence CC BY 4.0. Changed: fewer triangles, new pictures, skeleton and moves.";
        // the moves, in the order of the packs
        private const int Idle = 0, Walk = 1, Turn = 2, SweepL = 3, SweepR = 4, SlamL = 5, SlamR = 6, Roll = 7, Steam = 8, Roar = 9, Rise = 10, Up = 11, Falls = 12, Down = 13, Killed = 14, Arise = 15, Moves_ = 16;
        private const int Acts = Moves_;
        private const int Off = 0, Coming = 1, Fight = 2, Over = 3;
        private const int VRoar = 0, VHurt = 1, VKill = 2, VGrowl = 3;
        // ---- the numbers, the same as in rod.c ----
        private const float Health = 20000f /* his nape on hard, for every place in the server */, Worn = 4000f, WornMore = 2000f /* his open front on hard: alone, and for every place more. The normal one has half of both */, HeldFor = 6f /* so much longer he lies there: 14 seconds between the fall and getting up */, Standing = 0.4f /* his nape while he is well */, NapeWide = 5.2f, Forgets = 520f, Speed = 12.3f, TurnsBy = 17f;
        private const float UpFor = 8f /* so long he shows his front */, SteamFrom = 1.2f, SteamTo = 3.9f, SteamWide = 34f /* from the middle of his body */, HotFor = 0.9f, FallsAt = 1.62f, Beneath = 27f /* so close to the middle of his body nobody lives when he comes down */, FallThrows = 95f;
        private const float HotAt = 27f /* so close to the middle of his body the air is hot */, FaceHot = 17f, Burns = 2.4f /* so many seconds before his face and under him */, BurnsUp = 5f /* and while he shows his front */, Warm = 0.5f /* on his back it never gets worse than this */, BurstAt = 5.6f, BurstKills = 62f, BurstThrows = 240f, GoneAt = 10.5f;
        private const float Pace = 1f, Crush = 13f /* so close to where his hand comes down */;
        // ---- the town (Shiganshina): he comes from outside, hangs on the wall, breaks it and destroys the homes. The same numbers as in rod.c ----
        private const int Holds = 4, Weak_ = 8, Rages = 16, Outer = 32, Inner = 64;      // more of "flags": he hangs on the wall, a barrel has made him weak, every home is gone (older versions), he is still outside, he has broken the wall
        private const float TownBase = 20000f, TownMore = 10000f /* all of his health there: this, and so much for every place in the server. The same on normal and hard */, OuterShare = 0.25f /* so much of it he loses at the wall, then he breaks it */, OuterTakes = 0.1f /* at the wall everything but a barrel does only this much */, FallenTakes = 1.5f /* in the town, while he lies there or is weak. Else everything counts in full */;
        private const float BarrelsAlone = 8f, BarrelsMore = 2f /* so many barrels for that share: alone, and for every place more */, InnerBarrel = 0.5f /* in the town a barrel does this much of it */, OuterFor = 180f /* so long he hangs there if nobody stops him */;
        private const float HealAfter = 8f, HealBy = 0.002f /* of all his health, every second, when nobody has hurt him for so long */, RazeAll = 390f /* seconds for the whole town, when nobody disturbs him */, LostAt = 0.05f /* when only this much of the homes is left, the town has fallen */, Fury = 1.2f;
        private const float WallTop = 91f, ArmLong = 95.19f /* from his hips to his hands */, ArmOff = 3.61f, HipHigh = 12f, HipBack = 33f, HandsAt = 3f /* so far outside the middle of the wall his hands lie */, Through_ = -95f /* so far inside he is through the hole */;
        private const float WeakFor = 12f /* for every barrel */, WeakMost = 36f, WeakTakes = 1.5f, WeakSlow = 0.75f, RageKnocks = 1.3f, RazeWide = 80f, RazeMost = 150f /* so far around his arm the houses fall: more when he is late */, Hurry = 1.18f /* his blows are that much faster than they were drawn */, Wild = 1.1f;
        private const float BashLasts = 1.5f, BashHits = 0.95f, BashBack = 9f /* degrees he pulls back before he throws himself against the wall */;
        private const float BarrelEvery = 5f /* at the wall, for one player. Faster for more */, RoofEvery = 14f /* in the town they lie on roofs */, RoofFar = 190f, BarrelFalls = 14f, BarrelBig = 1.6f, BarrelNear = 9f /* in Shiganshina it is enough when it goes off so close to him */, BarrelKills = 4f, BarrelThrows = 14f, ThrowBy = 4f /* times as fast as your hand */, ThrowMost = 55f, ThrowLeast = 3f, GrabAt = 1.7f, HeldMost = 25f, FliesMost = 7f;
        private const int BarrelsMost = 8, RoofMost = 3;
        private static readonly float[] BarrelAt = { -84f, -72f, -60f, -36f, 36f, 60f, 72f, 84f };      // along the wall, from where his head is
        private static readonly int[] RazeWith = { SweepL, SweepR, SlamL, SlamR };
        private static readonly float[] Lasts = { 0f, 0f, 0f, 5f, 5f, 5f, 5f, 4.2f, 5f, 4f, 3f, UpFor, 5f, 10f, 1e9f, 5f };
        // when a blow gets you: the move, what of him (key bones), from when to when. Down: when it hits the ground, 0 = never
        private struct Blow { internal int Move, With; internal float From, To, Down; internal Blow(int m, int w, float f, float t, float d) { Move = m; With = w; From = f; To = t; Down = d; } }
        private static readonly Blow[] Blows =
        {
            new Blow(SweepL, LHand, 1.25f, 2.2f, 0f), new Blow(SweepR, RHand, 1.25f, 2.2f, 0f), new Blow(SlamL, LHand, 1.48f, 1.77f, 1.72f), new Blow(SlamR, RHand, 1.48f, 1.77f, 1.72f)
        };
        private static readonly Kit.Voice says = new Kit.Voice("rodrroar|rodrhurt1,rodrhurt2|rodrkill1|rodrgrowl1", new[] { 1f, 0.95f, 1f, 1f }, new[] { 1f, 1f, 1f, 1f });

        // ---- what is in the packs ----
        private sealed class Move { internal int Frames; internal float Ends; internal bool Loop; internal Vector3[] Hip; internal Vector2[] Goes; internal Quaternion[] Turn; }
        private sealed class Cap { internal int Bone, Limb; internal Vector3 A, B; internal float R; }
        private const int Parts = 3;                                 // skin, the open front, head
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
            var b = Forest.Bytes("rod.pak");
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
                mesh = new Mesh { name = "DoggoLeveling_RodTitan", hideFlags = HideFlags.HideAndDontSave, vertices = v, normals = no, uv = u, tangents = ta, boneWeights = w, bindposes = bind, subMeshCount = Parts };
                for (int k = 0; k < Parts; k++) { var t = new int[r.ReadInt32()]; for (int i = 0; i < t.Length; i++) t[i] = r.ReadUInt16(); if (t.Length % 2 == 1) r.ReadUInt16(); mesh.SetTriangles(t, k); }
            }
            had = kind;
            return true;
        }

        private static readonly Material[][] looks = { new Material[Parts], new Material[Parts] };
        private static readonly string[] Pictures = { "body", "front", "head" };
        private static bool Painted()
        {
            string who = "rod_";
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
                    m.SetFloat("_Glossiness", 0.4f); m.SetFloat("_Metallic", 0f);
                    if (i > 0 && m.HasProperty("_EmissionMap")) { m.SetTexture("_EmissionMap", t); m.SetColor("_EmissionColor", i == 1 ? new Color(0.75f, 0.62f, 0.5f) : new Color(0.3f, 0.22f, 0.18f)); m.EnableKeyword("_EMISSION"); }      // it glows by itself
                }
                looks[kind][i] = m;
            }
            return true;
        }

        // ---- how it stands ----
        private static int kind, phase, act = -1, flags, target = -1, cues, thin, blasts, lastAct;
        private static float phaseAt, actAt, health, most, part01, worn, yaw, heard, nextSend, nextFull, quiet, nextAttack, nextTarget, nextSteam, nextWay, lastHurt, nextGrunt, sinceSteam, climbs, nextRise, nextRoll, nextRoar, nextPath;
        private static Vector3 pos, home, roam;
        private static bool hunting, leads, soon; private static int angryAt; private static float angryUntil;
        // the town. plan: 0 none yet, 1 to the wall, 2 he holds on to it, 3 to the houses, 4 he smashes them, 7 he breaks the wall and comes through
        private static bool town, outer, inner, barrelsNew, fell, razed, cracked, seenHold; private static int plan, homesLeft, homesAll, bashCue, barrelSeq;
        private static float outerLeft, healMost = 1f, razeClock, rested, nextBurn, nextRoof, nextLost, weakUntil, bashAt = -100f, nextBash, nextTownHit, planAt, razeAt, nextCount, nextBarrel, nextBarrels, stuck, jit = 1f, nextJit, nextKick, lean, shake, shakeT, toldRubble, toldBarrel, toldGrab, toldShake;
        private static Vector3 goal; private static List<GameObject> homes;
        private sealed class Barrel { internal int Id, State, Who, Hand; internal Vector3 P, V, Home, Last; internal float T0, Sent = -100f, Next; internal GameObject Go; internal bool Seen; public override string ToString() => $"{Id}:{State}:{Who}:{P.x:0.0},{P.y:0.0},{P.z:0.0}"; }      // State: 0 it stands, 1 somebody holds it, 2 it flies
        private static readonly List<Barrel> barrels = new List<Barrel>();
        private static readonly Vector3[] handWas = new Vector3[2], handGoes = new Vector3[2];
        private const int Walks = 1, Turns = 2;
        // what I see
        private static GameObject root; private static Transform[] bone;
        private static Vector3 shown, hipWas, hipNow, shoved; private static float syaw, moveTime, blendAt, blendFor, oldTime, safeUntil, nextThrown, shoveAgain, toldOnly, nextPuff, hot, burnt, hissAt, flungAgain, warned, nextFire; private static bool burst;
        private static int playing = -1, before = -1; private static bool wasUpL, wasUpR;
        private static Quaternion[] was, now;
        private sealed class Stone { internal GameObject Go; internal Vector3 From, Way, To, Spin; internal float Born, Lasts, Wide, Next; internal bool Piece, Burns; }
        private sealed class Wave { internal Vector3 At; internal float Born, Far, Next; internal bool Hit; }        // it runs over the ground from where he stamped
        private static readonly List<Wave> waves = new List<Wave>();
        private static readonly List<Stone> stones = new List<Stone>();
        private static bool Built => root != null && bone != null;

        internal static bool Here => phase > Off && phase < Over;
        internal static Vector3 At => shown;
        internal static float Left01 => phase == Coming ? 1f : part01;
        internal static bool Is(Collider c) => root != null && c != null && c.transform.IsChildOf(root.transform);
        private static int Me => PhotonNetwork.InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : 1;
        // the hard one has twice the health, waits less and burns faster
        private static bool Hard => Frost.HardOf(Frost.RodTitan);
        private static bool InTown => town || (flags & (Outer | Inner)) != 0;
        private static float Whole => InTown ? TownBase + TownMore * Frost.Slots : Health * Frost.Slots * (Hard ? 1f : 0.5f);
        private static float BarrelHurts => Whole * OuterShare / (BarrelsAlone + BarrelsMore * (Frost.Slots - 1));
        private static float Front => (Worn + WornMore * (Frost.Slots - 1)) * (Hard ? 1f : 0.5f);
        private static float Knocks => (Hard ? 1.6f : 1f) * (Raging ? RageKnocks : 1f);            // how much further they throw you
        private static float ClockOf(int m, float t) => m != Down || t < 4.9f ? t : t > 4.9f + HeldFor ? t - HeldFor : 4.9f;      // he lies there
        private static bool IsDown => act == Down;
        private static bool Mad => part01 < 0.6f || IsInner;
        private static float Rate(int a) => a >= SweepL && a <= Roll || a == Roar ? Hurry : 1f;
        private static float ActTime => (Time.time - actAt) * Rate(act);
        /// <summary>He hangs on the wall with both hands.</summary>
        private static bool Grips => (flags & Holds) != 0 && phase == Fight;
        private static bool Weak => (flags & Weak_) != 0 && phase == Fight;
        private static bool Raging => (flags & Rages) != 0;
        /// <summary>He is still outside the wall of Shiganshina.</summary>
        private static bool IsOuter => (flags & Outer) != 0;
        /// <summary>He has broken the wall and is after the homes.</summary>
        private static bool IsInner => (flags & Inner) != 0;
        /// <summary>How much of a hit on his nape or his front counts just now.</summary>
        private static float Takes(int limb) => IsOuter ? OuterTakes : IsInner ? IsDown || Weak ? FallenTakes : 1f : (limb == 5 || IsDown ? 1f : Standing) * (Weak ? WeakTakes : 1f);
        /// <summary>How far he has to lean back so that his hands reach the top of the wall, and how far before him they are then.</summary>
        private static float LeanFor(float y) => Mathf.Asin(Mathf.Clamp((WallTop - y - HipHigh) / ArmLong, 0f, 0.95f)) * Mathf.Rad2Deg + ArmOff;
        private static float Reach(float y) => ArmLong * Mathf.Cos((LeanFor(y) - ArmOff) * Mathf.Deg2Rad) - HipBack;
        private static float BashLean(float u) => u < 0f || u > BashLasts ? 0f : u < 0.7f ? -BashBack * Mathf.SmoothStep(0f, 1f, u / 0.7f) : u < BashHits ? Mathf.Lerp(-BashBack, 2f, (u - 0.7f) / (BashHits - 0.7f)) : Mathf.Lerp(2f, 0f, (u - BashHits) / (BashLasts - BashHits));
        private static float DownLasts => Lasts[Down] + HeldFor;
        /// <summary>Hot steam comes out of him: nobody can stay on him.</summary>
        private static bool Steams => act == Steam && ActTime > SteamFrom && ActTime < SteamTo;
        private static bool NapeOpen => phase == Fight && !Steams;
        /// <summary>He is up on his arms and shows his front.</summary>
        private static bool Shows => phase == Fight && (act == Up || act == Rise && ActTime > 2f || act == Falls && ActTime < 0.9f);
        private static float Quick => (Mad ? 1.18f : 1.04f) * (Hard ? 1.08f : 0.94f) * Wild * (IsInner ? Fury : 1f) * (Weak ? WeakSlow : 1f) * jit;
        private static float YawOf(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
        private static Vector3 Ahead(float y) => Quaternion.Euler(0f, y, 0f) * Vector3.forward;
        private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        private static Vector3 Nape => bone[key[Neck]].TransformPoint(napeAt);

        private static readonly Kit.Passage passage = new Kit.Passage(4);
        private static readonly Kit.Life life = new Kit.Life();
        internal static void Clear() { life.Clear(); passage.Clear(); phase = Off; act = playing = -1; wasUpL = wasUpR = burst = false; flags = 0; root = null; foreach (var s in stones) if (s.Go != null) Object.Destroy(s.Go); bone = null; leads = hunting = false; shoved = Vector3.zero; hot = burnt = 0f; stones.Clear(); waves.Clear(); foreach (var b in barrels) if (b.Go != null) Object.Destroy(b.Go); barrels.Clear(); town = outer = inner = fell = cracked = seenHold = false; if (had >= 0) Tinted(false); Breach.Close(Breach.Side); outerLeft = razeClock = 0f; healMost = 1f; plan = homesLeft = homesAll = 0; homes = null; lean = shake = weakUntil = 0f; bashAt = -100f; jit = 1f; }
        private static void Remove()
        {
            if (root != null) Object.Destroy(root);
            says.Stop();
            Clear();
            quiet = Time.time + 2f;
        }

        internal static string Status()
        {
            if (phase == Coming) return "The Rod Reiss Titan is coming!";
            if (phase != Fight) return "He is not here.";
            string h = IsOuter || IsInner ? $"Rod Reiss Titan: {Mathf.CeilToInt(100f * part01)}% of {most:0}. " : $"Rod Reiss Titan: his nape {Mathf.CeilToInt(100f * part01)}%. ", more = "";
            if (IsOuter)
            {
                string wait = Grips ? $" He breaks through in {Mathf.CeilToInt(Mathf.Max(0f, outerLeft))} s, or when he is down to {100f * (1f - OuterShare):0}%." : "";
                return h + (Grips ? "He hangs on the wall. Grab the barrels on the wall and throw them at him!" : "He crawls to the wall from outside, right of the gate. Get up there!") + wait;
            }
            if (Weak) more += $" Weakened for {Mathf.CeilToInt(Mathf.Max(0f, weakUntil - Time.time))} s: he takes more damage.";
            if (homesAll > 0) more += $" Houses left: {homesLeft} of {homesAll}.";
            if (Steams || act == Steam) return h + "Steam! Stay away until it stops." + more;
            if (IsDown) return h + "He has fallen! Cut his nape!" + more;
            if (act == Falls) return h + "He comes down! Get out from under him!" + more;
            if (Shows) return h + $"His front is open! Hit what glows: {Mathf.FloorToInt(100f * worn)}% done." + more;
            if (IsInner) return h + "He destroys the town! Cut his nape before every home is gone. He heals when nobody hits him." + more;
            return h + "Come over his back and cut his nape. Keep away from his face: the air burns." + more;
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
            Ways.Who = 7; Ways.Clear();
            town = outer = Breach.Map; flags = town ? Outer : 0;
            if (town) { home = pos = shown = Breach.Outside; home.y = pos.y = shown.y = Frost.Ground(pos, 0f); yaw = syaw = YawOf(-Breach.Out(Breach.Side)); outerLeft = OuterFor; healMost = 1f; razeClock = 0f; Breach.Ready(); }
            most = health = Whole;
            part01 = 1f; worn = sinceSteam = climbs = 0f; target = -1; lastHurt = -100f; nextWay = nextRoll = nextRoar = nextPath = 0f; thin = blasts = 0; angryUntil = 0f; lastAct = -1;
            nextAttack = Time.time + 5.5f; nextSteam = Time.time + 20f; nextRise = Time.time + 22f;
            barrelSeq = 0; nextTownHit = nextBarrel = 0f; if (town) Homes(false);
            Next(Coming);
            Do(Arise);
            Tell(true);
            Link.Announce(town ? "The Rod Reiss Titan comes from outside, right of the gate! Get on the wall: barrels stand there" : "The Rod Reiss Titan is here! He is so hot that the air burns before his face");
        }
        internal static void Dismiss() { if (!Games.Host || phase == Off) return; Link.SendOwn("rod", 2, 0); Escapes(false); }
        /// <summary>He goes. lost: he has destroyed the town, and nobody gets anything for it.</summary>
        private static void Escapes(bool lost) { if (!Here || root == null) { if (lost) Plugin.Show("Shiganshina has fallen!"); Remove(); return; } if (lost) Sfx.Play("rodrroar", shown, 1f, 500f, 0.8f); Plugin.Show(lost ? "Shiganshina has fallen! The Rod Reiss Titan has destroyed the town" : "The Rod Reiss Titan disappears in his steam!"); Cloud(24); phase = Over; phaseAt = Time.time; act = -1; flags &= Inner; leads = false; passage.Go(shown); }
        internal static void Weaken(int percent)
        {
            if (!Games.Host || phase != Fight) { Plugin.Say("Not now: he can't be hurt", true); return; }
            health = Mathf.Max(1f, health * (100 - Mathf.Clamp(percent, 0, 99)) / 100f);
            part01 = health / most; soon = true;
            Plugin.Say($"The Rod Reiss Titan lost {percent}% of his health");
        }

        // ---- the host ----

        private static void Next(int to) { phase = to; phaseAt = Time.time; soon = true; }
        private static void Do(int what) { act = what; actAt = Time.time; cues = 0; soon = true; }
        private static void Say(int what) { Link.SendOwn("rod", 3, what); Speaks(what); }
        private static int Rolls(int n) => UnityEngine.Random.Range(0, n);
        private static float Wait(float a, float b) => UnityEngine.Random.Range(a, b) / Quick;
        private static void Tell(bool sure)
        {
            float t = Time.time;
            soon = false; nextSend = t + 0.125f; heard = t;
            var f = new[] { kind, phase, pos.x, pos.y, pos.z, yaw, act, act >= 0 ? t - actAt : 0f, part01, flags, hunting ? target : -1, worn, thin, blasts, t - phaseAt, most,
                Mathf.Max(0f, weakUntil - t), homesLeft, homesAll, t - bashAt < BashLasts ? t - bashAt : -1f, 1f, healMost, outerLeft, razeClock };      // from here on: newer versions only (weak for so long, homes left, homes, his blow against the wall, 1, how far he can heal, how long he still hangs there, how long he has been at the homes)
            if (sure) Link.SendOwn("rod", 0, f); else Link.SendFast("rod", 0, f);
        }

        private static float ActLasts => act == Down ? DownLasts : Lasts[act];
        private static void Lead(float dt)
        {
            float t = Time.time;
            Ways.Who = 7; pos = Kit.Apart(4, pos, dt);
            if (!leads) { leads = true; health = part01 * most; home = pos; nextAttack = t + 3f; nextSteam = t + 14f; nextRise = t + 16f; climbs = 0f; Ways.Who = 7; Ways.Clear(); town = (flags & (Outer | Inner)) != 0; outer = IsOuter; inner = IsInner; plan = 0; nextBarrel = t + 4f; foreach (var b in barrels) barrelSeq = Mathf.Max(barrelSeq, b.Id); if (town) Homes(true); rested = 0f; }
            if (act >= 0 && ActTime > ActLasts)
            {
                int done = act;
                act = -1; soon = true;
                if (done == Rise) Do(Up);
                if (done == Up) { Do(Falls); Say(VRoar); Link.Announce("He comes down! Get out from under him!"); }
                if (done == Falls || done == Down) { nextRise = t + Wait(20f, 27f) * (Hard ? 1f : 1.3f); nextAttack = t + 1f; }
                if (done == Steam) { nextSteam = t + Wait(15f, 21f) * (Hard ? 1f : 1.8f); nextAttack = t + 1.2f; }
            }
            if (phase == Coming) { if (act < 0) { Next(Fight); nextBarrel = 0f; } }
            else if (phase == Fight) { Find(t); Hunts(t, dt); Counted(t); }
            if (razeAt > 0f && t > razeAt) { razeAt = 0f; if (town) Razed(); }      // what his arm takes along
            BarrelsLead(t);
            if (act >= 0 && act < Moves_) Carry(dt);
            pos.y = Mathf.MoveTowards(pos.y, Frost.Ground(pos, pos.y), 8f * dt);
            if (t > nextFull) { nextFull = t + 3f; Tell(true); } else if (t > nextSend || soon) Tell(soon);
        }
        /// <summary>A blow takes him along.</summary>
        private static void Carry(float dt)
        {
            float b = ActTime, a = Mathf.Max(0f, b - dt * Rate(act));
            var d = Gone(act, ClockOf(act, b)) - Gone(act, ClockOf(act, a));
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
                if (Built && up > 14f && ToAxis(kv.Value) < 34f && kv.Value.y > Axis(kv.Value).y + 6f) on = true;
                if (d < near) { near = d; target = kv.Key; }
            }
            climbs = on ? climbs + 0.5f : Mathf.Max(0f, climbs - 0.25f);       // how long somebody has been up there
            hunting = target >= 0 && (near < Forgets || t < lastHurt + 10f);
        }

        /// <summary>Host, in the town: he heals when nobody has hurt him for a while, and the clock of the town runs.</summary>
        private static void Mends(float t, float dt)
        {
            if (plan != 7 && !IsDown && !Shows && act != Falls && act != Steam && act != Roll) razeClock += Weak ? dt * 0.5f : dt;      // his clock stands while you keep him busy
            if (t < lastHurt + HealAfter || part01 >= healMost) return;
            health = Mathf.Min(healMost * most, health + HealBy * most * dt); part01 = health / most;
            if (t > rested) { rested = t + 30f; Link.Announce("Nobody hurts him: he heals!"); }
        }

        private static readonly int[] can = new int[12]; private static int cans;
        private static void May(int what, int chance) { if (what == lastAct) chance = (chance + 1) / 2; for (; chance > 0 && cans < can.Length; chance--) can[cans++] = what; }
        private static void Hunts(float t, float dt)
        {
            flags = (plan == 2 ? Holds : 0) | (t < weakUntil ? Weak_ : 0) | (outer ? Outer : 0) | (inner ? Inner : 0);
            if (t > nextJit) { nextJit = t + UnityEngine.Random.Range(1.1f, 2.8f); jit = UnityEngine.Random.Range(0.88f, 1.24f); }      // never the same pace for long
            bool have = Place(target, out var head) && hunting;
            float far = have ? Flat(head, pos) : 1e9f, high = have ? head.y - pos.y : 0f, to = have ? Mathf.DeltaAngle(yaw, YawOf(head - pos)) : 0f;
            if (inner) Mends(t, dt);
            if (act >= 0)                                            // he still turns a little while he lifts his arm
            {
                float aim = act == SlamL ? 15f : act == SlamR ? -15f : 0f;      // his hand comes down that much beside his middle
                if (plan == 2 || plan == 4 || plan == 7) return;
                if (have && act >= SweepL && act <= SlamR && ActTime < 1f || have && act == Rise && ActTime < 1.4f) yaw = Mathf.MoveTowardsAngle(yaw, yaw + to + aim, TurnsBy * dt);
                return;
            }
            if (town && Town(t, dt, have, far, high, to)) return;
            if (!have) { Roams(t, dt); return; }
            if (t > nextRise && far < 150f && Mathf.Abs(to) < 60f) { Do(Rise); Say(VGrowl); Link.Announce("He pushes himself up. Hit his glowing front!"); return; }
            if (t > nextSteam && (climbs > 2.5f || sinceSteam > 0.06f)) { sinceSteam = climbs = 0f; thin++; Do(Steam); Link.Announce("Steam! Get off him!"); return; }
            if (t > nextRoll && climbs > 1.4f) { climbs = 0f; nextRoll = t + Wait(9f, 14f) * (Hard ? 1f : 1.7f); Do(Roll); Say(VGrowl); return; }
            if (t > nextAttack)
            {
                cans = 0;
                bool front = Mathf.Abs(to) < 70f; float side = to;    // + = to his right
                if (far < 108f && high < 34f && front)
                {
                    if (side > -25f) { May(SlamR, 3); May(SweepR, 2); }
                    if (side < 25f) { May(SlamL, 3); May(SweepL, 2); }
                }
                if (far < 130f && Mathf.Abs(to) < 45f && t > nextRoar) May(Roar, 2);
                if (cans > 0)
                {
                    int b = can[Rolls(cans)];
                    if (b == Roar) nextRoar = t + Wait(13f, 20f);
                    lastAct = b; Do(b); nextAttack = t + Lasts[b] / Rate(b) + (Rolls(5) < (Mad ? 3 : 1) ? 0.1f : Wait(0.2f, 1f) * (Hard ? 1f : 1.6f));       // furious: the next one follows at once
                    if (b == Roar) Say(VRoar); else if (Rolls(3) == 0) Say(VGrowl);
                    return;
                }
            }
            Goes(head, far, 72f, dt);
        }
        private static void Goes(Vector3 there, float far, float stop, float dt)
        {
            float want = YawOf(there - pos), off = Mathf.DeltaAngle(yaw, want);
            if (far > 8f) yaw = Mathf.MoveTowardsAngle(yaw, want, TurnsBy * Quick * dt);
            if (far > stop + 20f && Time.time > nextKick) { nextKick = Time.time + UnityEngine.Random.Range(0.9f, 2.4f); yaw += UnityEngine.Random.Range(-8f, 8f); }      // he throws himself about
            if (far > stop && Mathf.Abs(off) < 50f) { flags |= Walks; pos = Ways.Step(pos, pos + Ahead(yaw) * Mathf.Min(Speed * Quick * dt, far - stop)); }
            else if (Mathf.Abs(off) > 12f && far > 8f) flags |= Turns;
        }
        private static void Roams(float t, float dt)
        {
            if (t > nextWay) { nextWay = t + UnityEngine.Random.Range(9f, 20f); roam = home + new Vector3(UnityEngine.Random.Range(-70f, 70f), 0f, UnityEngine.Random.Range(-70f, 70f)); }
            Goes(roam, Flat(roam, pos), 9f, dt);
        }

        /// <summary>Somebody hit him. limb: 0 1 legs, 2 nape, 3 4 arms, 5 his open front, -1 the rest.</summary>
        private static void Damage(int limb, float amount, int who)
        {
            float t = Time.time;
            if (phase != Fight || !(amount > 0f)) return;
            if (limb != 2 && limb != 5) return;
            lastHurt = t; angryAt = who; angryUntil = t + 5f; soon = true;
            if (!Counts(limb)) return;
            float raw = amount; amount *= Takes(limb);
            if (limb == 2) sinceSteam += (town ? amount : raw) / most;
            bool calm = !Mad;
            if (Loses(amount)) return;
            if (town) { if (limb == 5 && inner && (worn += amount / Front) >= 1f) { worn = 0f; Do(Down); Say(VHurt); Link.Announce("His arms give way! Cut his nape!"); Tell(true); return; } if (t > nextGrunt) { nextGrunt = t + UnityEngine.Random.Range(7f, 12f); Say(VHurt); } return; }
            if (limb == 5 && (worn += amount / Front) >= 1f) { worn = 0f; Do(Down); Say(VHurt); Link.Announce("His arms give way! Cut his nape!"); Tell(true); return; }
            if (calm && Mad) { Say(VRoar); Link.Announce("The Rod Reiss Titan is furious!"); }
            else if (t > nextGrunt) { nextGrunt = t + UnityEngine.Random.Range(7f, 12f); Say(VHurt); }
        }
        /// <summary>So much less health. true: that was the end of him.</summary>
        private static bool Loses(float amount)
        {
            health -= amount; part01 = Mathf.Max(0f, health / most); soon = true;
            if (health <= 0f)
            {
                Next(Over); Do(Killed); Tell(true);
                Link.Announce("The Rod Reiss Titan is beaten! He is going to burst: get far away!");
                Won();
                return true;
            }
            return false;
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

        // ---- the town: the wall, the homes, the barrels ----

        /// <summary>Host: the homes of the town, as Ruins.cs finds them. Those that stand are counted.</summary>
        private static void Homes(bool later)
        {
            homes = new List<GameObject>();
            foreach (var c in Object.FindObjectsOfType<MeshCollider>())
            {
                if (!c.gameObject.name.StartsWith("House", StringComparison.Ordinal)) continue;
                var box = c.bounds;
                if (box.extents.y < 1f || box.extents.x > 30f || box.extents.z > 30f) continue;
                homes.Add(c.gameObject);
            }
            homesLeft = homes.Count; homesAll = later ? Mathf.Max(homesAll, homes.Count) : homes.Count;
        }
        private static void Counted(float t)
        {
            if (!town || homes == null || t < nextCount) return;
            nextCount = t + 1f;
            int n = 0; foreach (var g in homes) if (g != null && g.activeInHierarchy) n++;
            if (n != homesLeft) { homesLeft = n; soon = true; }
            if (inner && homesAll > 0 && n <= homesAll * LostAt) Fallen();
        }
        /// <summary>Host: he has destroyed the town. Nobody gets anything, and he goes.</summary>
        private static void Fallen()
        {
            Link.Announce("Shiganshina has fallen! The Rod Reiss Titan has destroyed the town");
            Link.SendOwn("rod", 2, 1); Escapes(true);
        }
        private static bool NextHome()
        {
            var r = Ruins.Near(pos, 4000f, Ruins.House, 0f);
            if (r == null) return false;
            goal = new Vector3(r.At.x, pos.y, r.At.z);
            return true;
        }
        /// <summary>So many homes should be down by now. He is never much slower than that, however far they stand apart.</summary>
        private static int Late() => homes == null ? 0 : Mathf.CeilToInt(homesAll * Mathf.Min(1f, razeClock / RazeAll)) - (homesAll - homesLeft);
        /// <summary>Host: what his arm takes along. The later he is, the more.</summary>
        private static void Razed()
        {
            var p = pos + Ahead(yaw) * 62f + Vector3.up * 4f; int want = Mathf.Clamp(Late(), 8, 64), was = Ruins.Downs;
            for (int i = 1; i <= 15 && Ruins.Downs - was < want; i++) Ruins.Smash(p, i <= 8 ? RazeWide * i / 8f : Mathf.Lerp(RazeWide, RazeMost, (i - 8) / 7f), 8);
            nextCount = 0f;
        }
        /// <summary>Straight there, whatever the game thinks about the ground: outside the wall and through the hole its titans never walk.</summary>
        private static bool Drags(Vector3 there, float stop, float fast, float dt)
        {
            float d = Flat(there, pos), want = d > 4f ? YawOf(there - pos) : yaw;
            if (d <= stop) return true;
            yaw = Mathf.MoveTowardsAngle(yaw, want, TurnsBy * 1.5f * Quick * dt);
            if (Mathf.Abs(Mathf.DeltaAngle(yaw, want)) > 50f) { flags |= Turns; return false; }
            flags |= Walks;
            pos = Vector3.MoveTowards(pos, new Vector3(there.x, pos.y, there.z), Mathf.Min(Speed * Quick * fast * dt, d - stop + 0.01f));
            return false;
        }
        /// <summary>Host: he has had enough. The wall breaks, and from now on he can heal, but never above what he has now.</summary>
        private static void HadEnough(float t, bool hurt)
        {
            plan = 7; planAt = t; cracked = false; healMost = part01; rested = 0f; soon = true;
            Say(VRoar);
            Link.Announce(hurt ? "He is furious! He is going to break the wall: get away from it!" : "He breaks through the wall! Get away from it!");
        }
        private static void Travel(Vector3 there, float far, float stop, float dt)
        {
            var was = pos;
            Goes(there, far, stop, dt);
            bool walks = (flags & Walks) != 0;
            stuck = walks && Flat(was, pos) < 0.3f * Speed * dt ? stuck + dt : Mathf.Max(0f, stuck - dt * 0.5f);
            if (stuck > 2.5f && walks) { var d = there - pos; d.y = 0f; pos += d.normalized * Mathf.Min(Speed * Quick * dt, d.magnitude); }      // something is in his way: he drags himself through it
        }
        /// <summary>Host, in Shiganshina: to the wall, up on it, through it, and to the homes. false: for now he fights as he does everywhere.</summary>
        private static bool Town(float t, float dt, bool have, float far, float high, float to)
        {
            Vector3 mid = Breach.At(Breach.Side), way = Breach.Out(Breach.Side); float inYaw = YawOf(-way);
            if (plan == 0) { plan = outer ? 1 : 3; planAt = t; stuck = 0f; goal = pos; if (inner && Vector3.Dot(pos - mid, way) > Through_ + 15f) { plan = 7; cracked = true; } else if (inner) NextHome(); }
            if (plan == 1)
            {
                goal = mid + way * (HandsAt + Reach(pos.y)); goal.y = pos.y;
                if (Flat(goal, pos) > 0.5f) { Drags(goal, 0.4f, 1.3f, dt); return true; }
                yaw = Mathf.MoveTowardsAngle(yaw, inYaw, TurnsBy * 2f * Quick * dt);
                if (Mathf.Abs(Mathf.DeltaAngle(yaw, inYaw)) > 2f) { flags |= Turns; return true; }
                plan = 2; planAt = t; nextBash = t + 2.6f; nextAttack = t + 7f; nextBarrel = 0f; flags |= Holds; soon = true;
                Say(VRoar);
                Link.Announce("He rears up and grips the wall! Grab the barrels on the wall with the grip and throw them at him");
                return true;
            }
            if (plan == 2)
            {
                outerLeft = Mathf.Max(0f, outerLeft - dt);
                yaw = inYaw + 5f * Mathf.Sin(t * 1.3f) * Mathf.Sin(t * 0.37f + 1f);
                if (t < bashAt + BashLasts) return true;
                if (part01 <= 1f - OuterShare || outerLeft <= 0f) { HadEnough(t, part01 <= 1f - OuterShare); return true; }
                if (t > nextBash) { bashAt = t; bashCue = 0; soon = true; nextBash = t + (Rolls(3) == 0 ? BashLasts + 0.1f : Wait(4f, 7f)); if (Rolls(4) == 0) Say(VGrowl); return true; }
                if (t > nextAttack && nextBash - t > 2f)
                {
                    int b = Rolls(5) < 2 && t > nextRoar ? Roar : Rolls(2) == 0 ? SweepL : SweepR;
                    if (b == Roar) { nextRoar = t + Wait(13f, 20f); Say(VRoar); } else if (Rolls(3) == 0) Say(VGrowl);
                    lastAct = b; Do(b); nextAttack = t + Lasts[b] / Rate(b) + Wait(4f, 8f) * (Hard ? 0.7f : 1f); nextBash = Mathf.Max(nextBash, t + Lasts[b] / Rate(b) + 0.3f);
                }
                return true;
            }
            if (plan == 7)                                           // he roars, throws himself against the wall, it breaks, and he crawls through
            {
                if (!cracked)
                {
                    flags |= Holds;
                    if (t < planAt + 2.4f) { yaw = Mathf.MoveTowardsAngle(yaw, inYaw, 10f * dt); return true; }
                    if (bashAt < planAt) { bashAt = t; bashCue = 0; soon = true; return true; }
                    if (t < bashAt + BashHits) return true;
                    cracked = true; outer = false; inner = true; flags = flags & ~(Holds | Outer) | Inner; planAt = t; health = Mathf.Min(health, healMost * most); homesAll = Mathf.Max(homesAll, homesLeft);
                    Tell(true);
                    Link.Announce("The wall is broken! Kill him before he destroys every home in Shiganshina");
                    for (int i = 1; i <= 4; i++) Ruins.Smash(mid - way * 45f + Vector3.up * 5f, 14f * i, 8);
                    return true;
                }
                if (t < planAt + 1.6f) return true;                  // his front comes down first
                goal = mid + way * (Through_ - 5f); goal.y = pos.y;
                if (Vector3.Dot(pos - mid, way) > Through_) { Drags(goal, 1f, 1.25f, dt); return true; }
                plan = 3; planAt = t; stuck = 0f; nextSteam = t + 12f; nextRise = t + Wait(14f, 20f); nextRoof = t + 3f; NextHome();
                return true;
            }
            if (have && t > nextSteam && (climbs > 2.5f || sinceSteam > 0.06f)) { sinceSteam = climbs = 0f; thin++; Do(Steam); Link.Announce("Steam! Get off him!"); return true; }      // his steam, as everywhere
            if (have && t > nextRoll && climbs > 1.4f) { climbs = 0f; nextRoll = t + Wait(9f, 14f) * (Hard ? 1f : 1.7f); Do(Roll); Say(VGrowl); return true; }
            bool hits = have && t > nextTownHit && t - planAt < 45f && far < 108f && high < 34f && Mathf.Abs(to) < 70f;      // on his way he still goes for those before him, but not all the time
            if (have && far < 200f && t > nextRise) { Do(Rise); Say(VGrowl); Link.Announce("He pushes himself up. Hit his glowing front!"); return true; }      // he still shows his front now and then
            if (plan == 3)
            {
                float d = Flat(goal, pos);
                if (d > 48f && t - planAt < 40f)
                {
                    if (hits) { nextTownHit = t + Wait(11f, 16f); nextAttack = 0f; return false; }
                    Travel(goal, d, 44f, dt);
                    return true;
                }
                plan = 4; planAt = t; razed = false;
                return true;
            }
            if (plan == 4)
            {
                if (razed) { if (NextHome()) { plan = 3; planAt = t; stuck = 0f; return true; } return false; }      // on to the next houses
                float want = YawOf(goal - pos), off = Mathf.DeltaAngle(yaw, want);
                if (Mathf.Abs(off) > 25f && t - planAt < 6f && Flat(goal, pos) > 8f) { yaw = Mathf.MoveTowardsAngle(yaw, want, TurnsBy * 2f * Quick * dt); flags |= Turns; return true; }
                int b = RazeWith[Rolls(4)];
                razed = true; lastAct = b; Do(b); razeAt = t + 1.7f / Hurry; planAt = t + Lasts[b] / Hurry; if (Rolls(2) == 0) Say(VGrowl);
                return true;
            }
            return false;
        }

        /// <summary>Where the wall is that he hangs on: the place between his hands on its top, and its foot on the side of the town.</summary>
        private static void WallAt(out Vector3 top, out Vector3 foot, out Vector3 along)
        {
            var to = Ahead(syaw); float r = Reach(shown.y);
            top = shown + to * r; top.y = WallTop; foot = shown + to * (r + HandsAt + 24f); along = Quaternion.Euler(0f, syaw + 90f, 0f) * Vector3.forward;
        }
        /// <summary>He throws himself against the wall, and he comes down from it: what everyone sees, hears and feels.</summary>
        private static void AtWall(bool have, Vector3 me)
        {
            if (lean > 30f) fell = true;
            else if (fell && lean < 4f)                               // all of him comes down from the wall
            {
                fell = false;
                var p = shown + Ahead(syaw) * 55f; p.y = shown.y + 0.5f;
                Sfx.Play("coloslam1", p, 1f, 320f, 0.7f); Sfx.Play("rumble", p, 1f, 320f, 0.7f);
                for (int i = -1; i <= 1; i++) { var q = p + Quaternion.Euler(0f, syaw + 90f, 0f) * Vector3.forward * (i * 36f); Dust(q, 30f, 12); Debris(q, 8, 18f); if (Games.Host) Ruins.Smash(q + Vector3.up * 3f, 26f, 8); }
                waves.Add(new Wave { At = p, Born = Time.time, Far = 110f });
            }
            if (!Grips || lean < 20f) return;
            float u = Time.time - bashAt;
            if (u < 0f || u > BashLasts) return;
            WallAt(out var top, out var foot, out var along);
            if ((bashCue & 1) == 0)
            {
                bashCue |= 1;
                Sfx.Play("coloswing", top, 1f, 220f, UnityEngine.Random.Range(0.7f, 0.85f));
                if (have && Flat(me, foot) < 80f && me.y < WallTop - 20f && Time.time > toldRubble) { toldRubble = Time.time + 5f; Plugin.Show("Rubble falls from the wall! Get away from under it"); Sfx.Play("rumble", me, 0.7f, 12f, 1.2f); }
            }
            if ((bashCue & 2) != 0 || u < BashHits) return;
            bashCue |= 2;
            Sfx.Play(Rolls(2) == 0 ? "coloslam1" : "coloslam2", top, 1f, 320f, UnityEngine.Random.Range(0.7f, 0.85f)); Sfx.Play("rumble", top, 1f, 320f, 0.8f);
            for (int i = -1; i <= 1; i++) { Dust(top + along * (i * 36f), 22f, 8); Dust(foot + along * (i * 30f), 20f, 6); }
            Debris(top + Ahead(syaw) * 6f, 12, 14f);
            for (int i = Detail.Much(5); i > 0; i--) Splits(top + Ahead(syaw) * 13f + along * UnityEngine.Random.Range(-45f, 45f) + Vector3.down * UnityEngine.Random.Range(2f, 20f), Ahead(syaw) * UnityEngine.Random.Range(3f, 9f) + Vector3.up * 2f, UnityEngine.Random.Range(1f, 2.4f));
            if (Games.Host) { var from = top + Ahead(syaw) * 14f + Vector3.down * 6f; Rain(from, foot + along * UnityEngine.Random.Range(-45f, 45f), 26f, Raging || Mad ? 9 : 6, 4.5f); }      // rubble for everyone: it kills where it lands
            if (have && Flat(me, top) < 75f && me.y > WallTop - 12f)  // on the wall it throws you about
            {
                Bits.Buzz(true, 0.9f, 0.25f); Bits.Buzz(false, 0.9f, 0.25f);
                if (Time.time > shoveAgain) { shoveAgain = Time.time + 0.8f; ThrowBack(me, top - Ahead(syaw) * 12f, 4f); }
                if (Time.time > toldShake) { toldShake = Time.time + 8f; Plugin.Show("He throws himself against the wall: it shakes!"); }
            }
        }

        private static Barrel BarrelOf(int id) { foreach (var b in barrels) if (b.Id == id) return b; return null; }
        /// <summary>Host: a new barrel here, if there is none yet.</summary>
        private static bool Stands(Vector3 p, float t)
        {
            foreach (var b in barrels) if (Flat(b.Home, p) < 4f) return false;
            p.y = Frost.Ground(p, p.y);
            barrels.Add(new Barrel { Id = ++barrelSeq, P = p, Home = p, T0 = t }); barrelsNew = true;
            return true;
        }
        private static Vector3 Flies(Barrel b, float u) => b.P + b.V * u + Vector3.down * (0.5f * BarrelFalls * u * u);
        /// <summary>Host: new barrels on the wall, those that are held too long, and where the flying ones go off.</summary>
        private static void BarrelsLead(float t)
        {
            int stand = 0; foreach (var b in barrels) if (b.State == 0) stand++;
            if (outer && phase == Fight && plan > 0 && plan < 7 && t > nextBarrel)
            {
                int people = Mathf.Max(1, Games.Places().Count);
                nextBarrel = t + (stand < 2 ? Mathf.Min(2.5f, BarrelEvery / people) : Mathf.Max(1f, BarrelEvery / people));
                if (barrels.Count < BarrelsMost)
                    for (int i = 0, k = Rolls(BarrelAt.Length); i < BarrelAt.Length; i++, k = (k + 1) % BarrelAt.Length)
                        if (Stands(Breach.Top(Breach.Side, BarrelAt[k]), t)) break;
            }
            if (inner && phase == Fight && plan != 7 && t > nextRoof)      // in the town they lie on roofs, not far from him
            {
                nextRoof = t + (stand < 1 ? 4f : RoofEvery);
                for (int i = barrels.Count - 1; i >= 0; i--) if (barrels[i].State == 0 && Flat(barrels[i].Home, pos) > RoofFar) { if (barrels[i].Go != null) Object.Destroy(barrels[i].Go); barrels.RemoveAt(i); barrelsNew = true; stand--; }
                float a = UnityEngine.Random.Range(0f, 360f);
                var on = stand < RoofMost && barrels.Count < BarrelsMost ? Ruins.Near(pos + Ahead(a) * UnityEngine.Random.Range(85f, 130f), 50f, Ruins.House, 6f) : null;
                if (on != null && Flat(on.At, pos) > 70f) Stands(new Vector3(on.At.x, on.At.y + on.Half.y, on.At.z), t);
            }
            if (inner && t > nextLost)                               // the house under it has fallen: it goes off down there
            {
                nextLost = t + 1f;
                for (int i = barrels.Count - 1; i >= 0; i--) { var b = barrels[i]; if (b.State != 0) continue; float y = Frost.Ground(b.Home, b.Home.y); if (b.Home.y - y > 3f) Blast(b, new Vector3(b.Home.x, y + 1f, b.Home.z), false); }
            }
            for (int i = barrels.Count - 1; i >= 0; i--)
            {
                var b = barrels[i];
                if (b.State == 1 && (t - b.T0 > HeldMost || b.Who != Me && !Games.HeadOf(b.Who, out _))) { b.State = 0; b.Who = 0; b.P = b.Home; b.T0 = t; barrelsNew = true; }      // back where it stood
                if (b.State != 2) continue;
                float u = t - b.T0; Vector3 p = Flies(b, u), was = b.Last;
                b.Last = p;
                bool hit = false, ends = u > FliesMost || p.y < pos.y - 40f;
                if (u > 0.15f && bone != null && phase == Fight) foreach (var c in caps) if (FromCap(c, was, p, out _) < BarrelBig * 0.5f) { hit = true; break; }
                if (!hit && !ends && u > 0.3f && Physics.Linecast(was, p, out var h, ~0, QueryTriggerInteraction.Ignore) && !(h.collider is CharacterController) && h.collider.GetComponentInParent<NetworkAssign>() == null) { ends = true; p = h.point; hit = phase == Fight && Is(h.collider); }
                if (!hit && ends && (outer || inner) && bone != null && phase == Fight) foreach (var c in caps) if (FromCap(c, p, p, out _) < BarrelNear) { hit = true; break; }
                if (hit || ends) Blast(b, p, hit);
            }
            if (barrelsNew || t > nextBarrels && (barrels.Count > 0 || town)) { barrelsNew = false; nextBarrels = t + 3f; TellBarrels(); }
        }
        /// <summary>All barrels, for everyone: how many, then nine numbers each (which, state, place, way, and who holds it or for how long it has been flying).</summary>
        private static void TellBarrels()
        {
            var f = new float[1 + 9 * barrels.Count]; int o = 1;
            f[0] = barrels.Count;
            foreach (var b in barrels)
            {
                f[o] = b.Id; f[o + 1] = b.State; f[o + 2] = b.P.x; f[o + 3] = b.P.y; f[o + 4] = b.P.z; f[o + 5] = b.V.x; f[o + 6] = b.V.y; f[o + 7] = b.V.z;
                f[o + 8] = b.State == 1 ? b.Who : b.State == 2 ? Time.time - b.T0 : 0f; o += 9;
            }
            Link.SendOwn("rod", 6, f);
        }
        private static void BarrelsHeard(float[] f)
        {
            int n = (int)f[0];
            if (n < 0 || n > 8 || f.Length < 1 + 9 * n) return;
            foreach (float x in f) if (!(x > -1e7f && x < 1e7f)) return;
            foreach (var b in barrels) b.Seen = false;
            for (int i = 0, o = 1; i < n; i++, o += 9)
            {
                int id = (int)f[o], st = (int)f[o + 1];
                if (st < 0 || st > 2) continue;
                Vector3 p = new Vector3(f[o + 2], f[o + 3], f[o + 4]), v = new Vector3(f[o + 5], f[o + 6], f[o + 7]);
                var b = BarrelOf(id);
                if (b == null) barrels.Add(b = new Barrel { Id = id, Home = p, T0 = Time.time, Last = p });
                b.Seen = true;
                if (st == 1 && (int)f[o + 8] == Me && Time.time < b.Sent + 1.5f) continue;      // I have just thrown it: the host knows in a moment
                if (st == 2) { float t0 = Time.time - Mathf.Max(0f, f[o + 8]); if (b.State != 2 || Mathf.Abs(t0 - b.T0) > 0.6f) b.T0 = t0; }
                else { if (b.State != st) b.T0 = Time.time; b.Who = st == 1 ? (int)f[o + 8] : 0; }
                b.P = p; b.V = v; b.State = st;
            }
            for (int i = barrels.Count - 1; i >= 0; i--) if (!barrels[i].Seen) { if (barrels[i].Go != null) Object.Destroy(barrels[i].Go); barrels.RemoveAt(i); }
        }
        /// <summary>Host: this player takes a barrel that stands there.</summary>
        private static void Grab(int id, int actor)
        {
            var b = BarrelOf(id);
            if (b == null || b.State != 0 || phase != Fight) return;
            foreach (var o in barrels) if (o.State == 1 && o.Who == actor) return;      // one at a time
            if (actor != Me && (!Games.HeadOf(actor, out var head) || Vector3.Distance(head, b.P) > 12f)) return;
            b.State = 1; b.Who = actor; b.T0 = Time.time; barrelsNew = true;
        }
        /// <summary>Host: he lets it go. Slowly: it stands where it stood. Fast: it flies.</summary>
        private static void Toss(int id, int actor, Vector3 from, Vector3 way)
        {
            var b = BarrelOf(id);
            if (b == null || b.State != 1 || b.Who != actor) return;
            if (actor != Me && Games.HeadOf(actor, out var head) && Vector3.Distance(head, from) > 15f) from = head;
            way = Vector3.ClampMagnitude(way, ThrowMost);
            if (way.magnitude < ThrowLeast) { b.State = 0; b.Who = 0; b.P = b.Home; b.V = Vector3.zero; }
            else { b.State = 2; b.P = b.Last = from; b.V = way; }
            b.T0 = Time.time; barrelsNew = true;
        }
        /// <summary>Host: it goes off. On him: he is weak for a while, and longer with every one.</summary>
        private static void Blast(Barrel b, Vector3 p, bool hit)
        {
            if (b.Go != null) Object.Destroy(b.Go);
            barrels.Remove(b); barrelsNew = true;
            Link.SendOwn("rod", 9, b.Id, p, hit ? 1 : 0); Bang(p, hit);
            if (!hit || phase != Fight) return;
            float t = Time.time;
            weakUntil = Mathf.Min(Mathf.Max(weakUntil, t) + WeakFor, t + WeakMost); soon = true; lastHurt = t; if (b.Who > 0) { angryAt = b.Who; angryUntil = t + 5f; }
            Say(VHurt);
            if (Loses(BarrelHurts * (inner ? InnerBarrel : 1f))) return;
            if (inner) Link.Announce("A barrel hits him! He is weak: for a moment you do more damage");
            else if (t > toldBarrel) { toldBarrel = t + 20f; Link.Announce($"A barrel hits him! {Mathf.CeilToInt(100f * part01)}% left: at {100f * (1f - OuterShare):0}% he has had enough"); }
        }
        /// <summary>What everyone sees of it. Who is close is thrown away, who is very close dies.</summary>
        private static void Bang(Vector3 p, bool hit)
        {
            Sfx.Play("blast", p, 1f, 170f, 0.8f);
            Air.Add(Air.Glow, true, p, Vector3.zero, 0.5f, 14f, 36f, 0f, 0f, 0f, new Color32(0xFF, 0xC8, 0x70, 0xFF));
            int n = Detail.Much(10);
            for (int i = 0; i < n; i++) { var d = UnityEngine.Random.onUnitSphere; Air.Fire(p + d * 2f, d * 13f + Vector3.up * 5f, 6f, 0.9f); if (i % 2 == 0) Air.Smoke(p + d * 3f, d * 9f + Vector3.up * 4f, 11f, 2.2f, Dark); }
            Debris(p, 8, 15f);
            if (hit) { Cloud(8); Sfx.Play("flame", p, 1f, 200f, 0.7f); }
            var pm = PlayerManager.instance;
            if (pm == null || pm.centerEyeAnchor == null || Gym.Inside) return;
            var me = pm.centerEyeAnchor.transform.position; float far = Vector3.Distance(me, p);
            if (far < BarrelKills) GotMe();
            else if (far < BarrelThrows) { ThrowBack(me, p, Mathf.Lerp(22f, 8f, far / BarrelThrows)); Bits.Buzz(true, 1f, 0.3f); Bits.Buzz(false, 1f, 0.3f); }
        }
        /// <summary>My hands: the grip takes a barrel that stands there, letting go throws it.</summary>
        private static void Hands(PlayerManager pm, float dt)
        {
            bool can = phase == Fight && !StaticVariables.killed && !StaticVariables.grabbed && !Menus.Open && !QuestMenu.Points;
            for (int k = 0; k < 2; k++)
            {
                var hand = k == 0 ? pm.leftHandAnchor : pm.rightHandAnchor;
                if (hand == null) continue;
                var p = hand.position;
                if (dt > 0.001f) handGoes[k] = Vector3.Lerp(handGoes[k], (p - handWas[k]) / dt, 0.4f);
                handWas[k] = p;
                var grip = k == 0 ? Raw.LHandTrigger : Raw.RHandTrigger;
                Barrel mine = null, near = null; float best = GrabAt;
                foreach (var b in barrels)
                {
                    if (b.State == 1 && b.Who == Me && b.Hand == k) mine = b;
                    if (b.State != 0) continue;
                    float off = Vector3.Distance(p, b.P + Vector3.up * (BarrelBig * 0.5f));
                    if (off < best) { best = off; near = b; }
                    if (off < 3.5f && Time.time > toldGrab) { toldGrab = Time.time + 25f; Plugin.Show("A barrel! Hold the grip to take it, let go to throw it at him"); }
                }
                if (mine != null)
                {
                    if (can && OVRInput.Get(grip)) continue;
                    var way = Vector3.ClampMagnitude(handGoes[k] * ThrowBy, ThrowMost);
                    Throw(mine.Id, p, way);
                    if (way.magnitude >= ThrowLeast) { Sfx.Play("launch", p, 0.8f, 20f, 0.9f); Bits.Buzz(k == 0, 0.8f, 0.12f); }
                    continue;
                }
                if (!can || near == null || !OVRInput.GetDown(grip)) continue;
                Take(near.Id, k);
                Bits.Buzz(k == 0, 0.6f, 0.1f);
            }
        }
        /// <summary>I take this barrel into this hand: the host says whether I got it.</summary>
        private static void Take(int id, int hand)
        {
            var b = BarrelOf(id);
            if (b == null || b.State != 0) return;
            b.Hand = hand;
            if (Games.Host) Grab(id, Me); else Link.SendOwn("rod", 7, id);
        }
        /// <summary>I let my barrel go, from here and this fast.</summary>
        private static void Throw(int id, Vector3 from, Vector3 way)
        {
            var b = BarrelOf(id);
            if (b == null || b.State != 1 || b.Who != Me) return;
            if (Games.Host) { Toss(id, Me, from, way); return; }
            Link.SendOwn("rod", 8, id, from, way);
            b.Sent = b.T0 = Time.time;                               // what the host will say in a moment
            if (way.magnitude < ThrowLeast) { b.State = 0; b.P = b.Home; b.V = Vector3.zero; } else { b.State = 2; b.P = b.Last = from; b.V = way; }
        }
        private static GameObject BarrelLooks()
        {
            var g = Bits.Thing("propbarrel");
            if (g != null) return g;
            g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);      // without the pack of models
            var c = g.GetComponent<Collider>(); if (c != null) Object.Destroy(c);
            return g;
        }
        /// <summary>Where every barrel is on my screen.</summary>
        private static void BarrelsShown(PlayerManager pm)
        {
            float t = Time.time;
            for (int i = barrels.Count - 1; i >= 0; i--)
            {
                var b = barrels[i];
                if (b.State == 2 && !Games.Host && t - b.T0 > FliesMost + 3f) { if (b.Go != null) Object.Destroy(b.Go); barrels.RemoveAt(i); continue; }      // the host's word never came
                if (b.Go == null) { b.Go = BarrelLooks(); if (b.Go == null) continue; }
                Vector3 p = b.P; var turn = Quaternion.Euler(0f, b.Id * 50f, 0f); float size = BarrelBig;
                if (b.State == 1)
                {
                    size = BarrelBig * 0.55f;
                    var hand = pm == null ? null : b.Hand == 0 ? pm.leftHandAnchor : pm.rightHandAnchor;
                    if (b.Who == Me && hand != null) { p = hand.position + hand.forward * 0.55f + Vector3.down * 0.3f; turn = Quaternion.Euler(0f, hand.eulerAngles.y, 0f); }
                    else if (Games.HeadOf(b.Who, out var head)) p = head + Vector3.down * 0.7f;
                }
                else if (b.State == 2)
                {
                    p = Flies(b, Mathf.Max(0f, t - b.T0)); turn = Quaternion.Euler(t * 400f, b.Id * 50f, 0f);
                    if (t > b.Next) { b.Next = t + 0.06f; Air.Smoke(p, Vector3.up, 2.2f, 0.9f, Dark); }
                }
                else if (t > b.Next) { b.Next = t + UnityEngine.Random.Range(0.3f, 0.7f); Bits.AddBit("bspark", p + Vector3.up * (BarrelBig * 1.1f), UnityEngine.Random.insideUnitSphere + Vector3.up * 2f, 0.6f, 0.35f, 0.02f, false); }      // its fuse glows: you see where they stand
                b.Go.transform.SetPositionAndRotation(p, turn);
                b.Go.transform.localScale = Vector3.one * size;
            }
        }

        // ---- messages ----

        internal static bool Message(PunPlayer who, string what, object[] d)
        {
            if (what != "rod") return false;
            if (d.Length < 3 || !(d[1] is int op)) return true;
            if (op == 0)
            {
                if (!who.IsMasterClient || Games.Host || Time.time < quiet || passage.Going || !(d[2] is float[] f) || f.Length < 16) return true;
                foreach (float x in f) if (!(x > -1e9f && x < 1e9f)) return true;
                int k = (int)f[0], p = (int)f[1], a = (int)f[6];
                if (k != 0 || p <= Off || p > Over || a < -1 || a >= Acts || p == Over && phase == Off) return true;
                if (phase != Off && k != kind) { if (root != null) Object.Destroy(root); Clear(); }
                bool fresh = phase == Off, dies = p == Over && phase != Over;
                kind = k;
                if (!Read()) return true;
                pos = new Vector3(f[2], f[3], f[4]); yaw = f[5] % 360f;
                if (fresh) { Clear(); shown = pos; syaw = yaw; }
                float at = Time.time - Mathf.Max(0f, f[7]);
                if (a != act || a >= 0 && Mathf.Abs(at - actAt) > 0.5f) { bool same = a == act; act = a; actAt = at; if (!same || at > actAt + 1f) cues = 0; }
                part01 = Mathf.Clamp01(f[8]); flags = (int)f[9]; target = (int)f[10]; hunting = target >= 0;
                worn = f[11]; thin = (int)f[12]; blasts = (int)f[13]; phaseAt = Time.time - f[14]; most = Mathf.Max(1f, f[15]);
                phase = p; heard = Time.time; leads = false;
                if (f.Length >= 21)
                {
                    if (f.Length >= 24) { healMost = Mathf.Clamp01(f[21]); outerLeft = Mathf.Clamp(f[22], 0f, 600f); razeClock = Mathf.Clamp(f[23], 0f, 1e5f); }
                    weakUntil = Time.time + Mathf.Clamp(f[16], 0f, 60f); homesLeft = (int)f[17]; homesAll = (int)f[18];
                    if (f[19] >= 0f) { float began = Time.time - f[19]; if (Mathf.Abs(began - bashAt) > 0.5f) { bashAt = began; bashCue = 0; } }
                }
                else homesAll = 0;                                 // an older host: no wall, no barrels
                if (dies) Won();
            }
            else if (op == 1) { if (Games.Host && d.Length > 4 && d[2] is int limb && d[3] is float amount && d[4] is Vector3 at && Frost.Sees(who) && at.sqrMagnitude < 1e10f && Link.Few(who, "rodhit", 6, 0.3f)) Damage(limb, amount, who.ActorNumber); }
            else if (op == 2) { if (who.IsMasterClient && !Games.Host && phase > Off) Escapes(d[2] is int how && how == 1); }
            else if (op == 3) { if (d[2] is int v && v >= 0 && v < says.Count && phase > Off && (v == VKill || who.IsMasterClient) && Link.Ready(who, "rodvoice" + v, 0.8f)) Speaks(v); }
            else if (op == 5) { if (who.IsMasterClient && !Games.Host && phase == Fight && d.Length > 7 && d[2] is int s && d[3] is Vector3 a1 && d[4] is Vector3 b1 && d[5] is float w && d[6] is int many && d[7] is float big && a1.sqrMagnitude < 1e8f && b1.sqrMagnitude < 1e8f && w > 0f && w < 200f && big > 0f && big < 20f && Link.Ready(who, "rodrain", 0.25f)) Rains(s, a1, b1, w, Mathf.Clamp(many, 1, 16), big); }
            else if (op == 6) { if (who.IsMasterClient && !Games.Host && phase > Off && d[2] is float[] g && g.Length >= 1 && Link.Few(who, "rodbars", 8, 0.25f)) BarrelsHeard(g); }
            else if (op == 7) { if (Games.Host && phase == Fight && d[2] is int id7 && Frost.Sees(who) && Link.Few(who, "rodgrab", 4, 0.3f)) Grab(id7, who.ActorNumber); }
            else if (op == 8) { if (Games.Host && phase == Fight && d.Length > 4 && d[2] is int id8 && d[3] is Vector3 from8 && d[4] is Vector3 way8 && from8.sqrMagnitude < 1e8f && way8.sqrMagnitude < 1e6f && Frost.Sees(who) && Link.Few(who, "rodtoss", 4, 0.3f)) Toss(id8, who.ActorNumber, from8, way8); }
            else if (op == 9) { if (who.IsMasterClient && !Games.Host && phase > Off && d.Length > 4 && d[2] is int id9 && d[3] is Vector3 at9 && d[4] is int hit9 && at9.sqrMagnitude < 1e8f) { var gone = BarrelOf(id9); if (gone != null) { if (gone.Go != null) Object.Destroy(gone.Go); barrels.Remove(gone); } Bang(at9, hit9 != 0); } }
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
        private static readonly Color32 White = new Color32(0xEE, 0xEC, 0xE8, 0xD2), Warm_ = new Color32(0xF2, 0xD2, 0xB4, 0xC4), Dark = new Color32(0x4A, 0x40, 0x3A, 0xA0);
        /// <summary>Steam all over him.</summary>
        private static void Cloud(int n)
        {
            if (bone == null) return;
            n = Detail.Much(n);
            for (int i = 0; i < n; i++)
            {
                var c = caps[Rolls(caps.Length)];
                var p = bone[c.Bone].TransformPoint(Vector3.Lerp(c.A, c.B, UnityEngine.Random.value)); var away = UnityEngine.Random.onUnitSphere; away.y *= 0.3f;
                Air.Smoke(p + away * c.R, away * UnityEngine.Random.Range(8f, 18f) + Vector3.up * 7f, UnityEngine.Random.Range(17f, 33f), UnityEngine.Random.Range(1.9f, 3.1f), i % 3 == 0 ? Warm_ : White);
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
                Air.Smoke(p + d * 12f + Vector3.up * 3f, d * (46f * how) + Vector3.up * 3f, 22f * puff, 3f + how * 0.12f, i % 2 == 0 ? Warm_ : Dark);
                Air.Smoke(p + d * 8f + Vector3.up * UnityEngine.Random.Range(15f, 60f), d * (6f + 8f * how) + Vector3.up * (10f + 3f * how), 26f * puff, 4.2f + how * 0.12f, i % 2 == 0 ? White : Warm_);
                if (i % 2 == 0) Air.Fire(p + d * UnityEngine.Random.Range(6f, 24f) + Vector3.up * UnityEngine.Random.Range(2f, 30f), d * (24f * Mathf.Max(1f, how * 0.5f)) + Vector3.up * (9f + how * 3f), 9f * puff, 1.3f + how * 0.07f);
            }
            Debris(p + Vector3.up * 3f, 22, 26f);
            Sfx.Play("blast", p, 1f, 400f, 0.42f); Sfx.Play("rumble", p, 1f, 400f, 0.6f);
        }
        private static bool Build()
        {
            if (root != null) return true;
            if (!Read() || !Painted()) return false;
            Ape.Borrow();
            root = new GameObject("DoggoLeveling_RodTitan");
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
            r.localBounds = new Bounds(Vector3.zero, Vector3.one * 330f);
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
            if (act == Up) return Up;                                // goes round while he holds himself up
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
            moveTime = at >= 0f ? Mathf.Min(at, o.Ends) : moveTime + dt * (m == Walk ? Quick * Pace : 1f);
            if (o.Loop) moveTime %= o.Ends; else moveTime = Mathf.Min(moveTime, o.Ends);
            if (mix < 1f && before >= 0) { oldTime = (oldTime + dt) % moves[before].Ends; Sample(before, oldTime, was, out hipWas); }
            Sample(m, moveTime, now, out hipNow);
            if (mix < 1f) hipNow = Vector3.Lerp(hipWas, hipNow, mix);
            for (int i = 0; i < bones; i++) { if (mix < 1f) now[i] = Quaternion.Slerp(was[i], now[i], mix); bone[i].localRotation = now[i]; }
            bone[key[Hips]].localPosition = hipNow;
        }

        // ---- rubble ----

        private static readonly Color32 Ash = new Color32(0x42, 0x3C, 0x38, 0xB0), Earth = new Color32(0x86, 0x78, 0x68, 0xC0);
        /// <summary>What a hand throws up, and where it comes down again: the same on every screen.</summary>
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
            Link.SendOwn("rod", 5, seed, from, around, wide, many, big); Rains(seed, from, around, wide, many, big);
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
        /// <summary>A broken piece that flies off, lies there and is gone.</summary>
        private static void Splits(Vector3 at, Vector3 way, float wide, bool burns = false)
        {
            if (stones.Count > 40) return;
            stones.Add(new Stone { Go = Ape.Stone(1 + Rolls(4), at, wide), From = at, Way = way, Spin = UnityEngine.Random.onUnitSphere * 360f, Born = Time.time, Lasts = UnityEngine.Random.Range(2.2f, 3.4f), Wide = wide, Piece = true, Burns = burns });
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
                    if (s.Burns && Time.time > s.Next && t < 1.8f) { s.Next = Time.time + 0.09f; Air.Fire(q, s.Way * 0.15f, s.Wide * 0.55f, 0.5f); }
                    s.From = q; s.Go.transform.position = q + Vector3.down * Mathf.Max(0f, (t - s.Lasts + 0.5f) * 2f * s.Wide); s.Go.transform.Rotate(s.Spin * dt, Space.World);
                    continue;
                }
                float u = Mathf.Min(t, s.Lasts);
                var p = s.From + s.Way * u + Vector3.down * (7f * u * u); var v = s.Way + Vector3.down * (14f * u);
                if (s.Go != null) { s.Go.transform.position = p; s.Go.transform.Rotate(s.Spin * dt, Space.World); }
                if (have && t < s.Lasts && ToLine(p, me, me + Vector3.down * 1.4f) < s.Wide * 0.45f + 0.8f) GotMe();
                if (Time.time > s.Next)                              // hot smoke behind it, and embers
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
                for (int k = 0; k < 3; k++) Air.Fire(s.To + UnityEngine.Random.insideUnitSphere * s.Wide * 0.4f, Vector3.up * 3f, s.Wide * 0.5f, 0.9f);
                Sfx.Play(i % 2 == 0 ? "crash" : "coloslam2", s.To, 1f, 90f, UnityEngine.Random.Range(0.75f, 1.05f));
                if (Games.Host) Ruins.Smash(s.To, 8f, 4);
            }
        }

        // ---- me ----

        private static void GotMe(bool dead = false)
        {
            var pm = PlayerManager.instance;
            if (pm == null || Gym.Inside || StaticVariables.killed || StaticVariables.grabbed || Time.time < safeUntil || !(Here || dead)) return;
            safeUntil = Time.time + 8f; hot = 0f;
            if (!dead) Say(VKill);
            Kit.Kills("The Rod Reiss Titan got you", Frost.RodTitan);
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
        // the middle of his body: the line from his hips to his head
        private static Vector3 Axis(Vector3 p) { Vector3 a = bone[key[Hips]].position, l = bone[key[Head]].position - a; return a + l * Mathf.Clamp01(Vector3.Dot(p - a, l) / Mathf.Max(1e-6f, l.sqrMagnitude)); }
        private static float ToAxis(Vector3 p) => Vector3.Distance(p, Axis(p));
        private static float ToAxisFlat(Vector3 p) { var a = bone[key[Hips]].position; var b = bone[key[Head]].position; a.y = b.y = p.y; return ToLine(p, a, b); }
        /// <summary>The hot air round him. Before his face and under him it kills, on his back it is only warm.</summary>
        private static void Heat(Vector3 me, float dt)
        {
            var on = Axis(me); float d = Vector3.Distance(me, on); var face = Vector3.Distance(me, bone[key[Head]].position + Ahead(syaw) * 5f);
            bool above = me.y > on.y + 5f && Vector3.Dot(me - bone[key[Head]].position, Ahead(syaw)) < 3f;
            bool near = !IsDown && (d < HotAt || face < FaceHot);
            if (near && above) burnt = burnt > Warm ? Mathf.Max(Warm, burnt - dt * 0.4f) : Mathf.Min(Warm, burnt + dt / 14f);
            else if (near) burnt += dt / ((Shows ? BurnsUp : Burns) * (Hard ? 0.8f : 1.2f));
            else burnt = Mathf.Max(0f, burnt - dt * 0.55f);
            if (burnt < 0.2f || !near) return;
            if (Time.time > warned) { warned = Time.time + (above ? 9f : 1.6f); Plugin.Show(above ? "It is hot up here, but you can stay" : "The air burns! Get away from his face and his belly"); if (!above) Sfx.Play("flame", me, 1f, 12f, 0.8f); }
            if (above) return;
            Bits.Buzz(true, 0.25f + 0.6f * burnt, 0.05f); Bits.Buzz(false, 0.25f + 0.6f * burnt, 0.05f);
            if (Time.time > nextFire) { nextFire = Time.time + 0.16f; var p = me + UnityEngine.Random.onUnitSphere * 2.2f; Air.Fire(p, Vector3.up * 2.5f, 0.5f + burnt, 0.5f); }
            if (burnt >= 1f) { burnt = 0f; GotMe(); }
        }
        private static void Catches(Vector3 me, float dt)
        {
            var feet = me + Vector3.down * 1.4f;
            float t = ActTime, up = me.y - shown.y, beside = ToAxisFlat(me);
            if (phase == Over)                                       // he bursts
            {
                if (act != Killed || t < BurstAt || t > BurstAt + 0.4f || passage.Going) return;
                float d = Vector3.Distance(me, Axis(me));
                if (d < BurstKills) GotMe(true); else if (d < BurstThrows && Time.time > flungAgain) { flungAgain = Time.time + 2f; safeUntil = Mathf.Max(safeUntil, Time.time + 1.5f); Kit.Fling(me, shown, Knocks * Mathf.Lerp(80f, 20f, (d - BurstKills) / (BurstThrows - BurstKills))); Plugin.Show("The explosion throws you away!"); }
                return;
            }
            if (phase == Coming)
            {
                if (act == Arise && t < 0.6f) { if (beside < 30f && up < 60f) GotMe(); else if (beside < 150f && !IsOuter && Time.time > flungAgain) { flungAgain = Time.time + 2f; safeUntil = Mathf.Max(safeUntil, Time.time + 1.5f); Kit.Fling(me, shown, Knocks * Mathf.Lerp(60f, 14f, (beside - 30f) / 120f)); } }
                return;
            }
            if (phase != Fight) return;
            if (Steams && ToAxis(me) < SteamWide)                    // his steam: off him, and who stays in it burns
            {
                hot += dt;
                if (Time.time > shoveAgain) { shoveAgain = Time.time + 0.45f; ThrowBack(me, Axis(me), 32f); if (hot < 0.6f) Plugin.Show("Hot steam! Get away from him"); }
                Bits.Buzz(true, 0.5f, 0.05f); Bits.Buzz(false, 0.5f, 0.05f);
                if (hot > HotFor) { GotMe(); return; }
            }
            else hot = Mathf.Max(0f, hot - dt * 0.7f);
            Heat(me, dt);
            if (!Here || StaticVariables.killed) return;
            if (act < 0 && (playing == Walk || playing == Turn))      // under his hands and under his belly while he crawls
            {
                if (up < 12f && (From(LHand, me, feet) < 0.2f || From(RHand, me, feet) < 0.2f)) { GotMe(); return; }
                if (playing == Walk && up < 7f && beside < 15f) GotMe();
                return;
            }
            if (act == Roll && t > 1.1f && t < 3.1f && Time.time > shoveAgain && ToAxis(me) < 32f && me.y > Axis(me).y + 6f) { shoveAgain = Time.time + 1.2f; Kit.Fling(me, Axis(me), 36f); Plugin.Show("He shakes you off!"); }
            if (act == Roar && t > 1.25f && t < 2.8f && Time.time > shoveAgain)      // his breath: a hot storm before him
            {
                var to = me - bone[key[Head]].position; float d = to.magnitude; to.y = 0f;
                if (d < 95f && Vector3.Angle(to, Ahead(syaw)) < 38f) { shoveAgain = Time.time + 0.5f; ThrowBack(me, bone[key[Head]].position, Mathf.Lerp(38f, 12f, d / 95f)); }
            }
            if (act == Falls && t > FallsAt - 0.12f && t < FallsAt + 0.35f)       // all of him comes down
            {
                if (beside < Beneath && up < 26f && me.y < Axis(me).y + 9f) { GotMe(); return; }
                if (beside < FallThrows && up < 22f && beside >= Beneath && Time.time > flungAgain) { flungAgain = Time.time + 2f; shoveAgain = Time.time + 1f; Kit.Fling(me, Axis(me), Knocks * Mathf.Lerp(58f, 16f, (beside - Beneath) / (FallThrows - Beneath))); }
            }
            foreach (var b in Blows)
            {
                if (b.Move != act || t < b.From || t > b.To + 0.3f) continue;
                if (t < b.To && From(b.With - 2, me, feet) < 1f) { GotMe(); return; }      // from the elbow down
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
        /// <summary>This part of him can be hurt just now. 2 his nape, 5 his open front.</summary>
        private static bool Counts(int limb) => limb == 2 ? NapeOpen : limb == 5 && Shows;
        private static string Where() => Steams ? "The steam is too hot" : IsOuter ? "Blades do next to nothing here. Throw the barrels on the wall at him!" : IsDown ? "Only his nape counts now" : Shows ? "Only his nape and what glows on his front count" : "Only his nape counts";
        private static void Hurt(int limb, float amount, Vector3 at, bool blade = false)
        {
            Kit.Cut(at, amount);
            if (limb == 2) { life.Struck(root.transform, at, 5f); Plugin.Show($"His nape! {amount * Takes(2):0}"); Bits.Buzz(true, 1f, 0.2f); Bits.Buzz(false, 1f, 0.2f); }
            else Plugin.Show($"His open front! {amount * Takes(5):0}");
            if (Games.Host) Damage(limb, amount, Me); else Link.SendOwn("rod", 1, limb, amount, at);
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
                if (!Cuts.In(Cuts.Who.Rod, h)) continue;
                int force = Cuts.Force(h);
                Cuts.Done(pm, h, force, Cuts.Weak);
                Hurt(limb, force, at, true);
            }
        }
        /// <summary>A thunder spear went off here: only close to his nape, or at his open front, it does something.</summary>
        internal static void Speared(Vector3 p, int amount)
        {
            if (!(Here && phase == Fight) || bone == null) return;
            if (Vector3.Distance(p, Nape) <= NapeWide + 3f) { if (Counts(2)) Hurt(2, amount, p); else Past(p); return; }
            if (!Counts(5)) return;
            foreach (var c in caps) if (c.Limb == 5 && FromCap(c, p, p, out _) < 5f) { Hurt(5, amount, p); return; }
        }

        internal static void Thrown(Vector3 p, float reach, int amount)
        {
            if (!(phase == Fight) || Time.time < nextThrown) return;
            int limb = Hit(p, p, Mathf.Min(reach, 6f), out var at, out bool past);
            if (limb < 0) { if (past || Closest(p, p, out float off, out at) >= -1 && off <= reach) { nextThrown = Time.time + 0.4f; Past(at); } return; }
            nextThrown = Time.time + 0.4f;
            Hurt(limb, amount, at);
        }
        /// <summary>The middle of his open front.</summary>
        private static Vector3 Glows() { var p = Vector3.zero; int n = 0; foreach (var c in caps) if (c.Limb == 5) { p += bone[c.Bone].TransformPoint((c.A + c.B) * 0.5f); n++; } return n > 0 ? p / n : Body(0.7f); }
        internal static bool AimFor(Vector3 start, Vector3 dir, float far, out Vector3 found)
        {
            found = Vector3.zero;
            if (phase != Fight || bone == null) return false;
            float least = 0.8f; bool any = false;
            for (int i = 0; i < 4; i++)
            {
                if (i == 3 && !Shows) continue;
                Vector3 p = i == 0 ? Nape : i == 1 ? bone[key[LFore]].position : i == 2 ? bone[key[RFore]].position : Glows(), w = p - start;
                if (w.magnitude > far || Vector3.Dot(w.normalized, dir) < least) continue;
                least = Vector3.Dot(w.normalized, dir); found = p; any = true;
            }
            return any;
        }

        /// <summary>Before he bursts he swells, faster and faster.</summary>
        private static float Swells() { if (act != Killed || phase != Over || passage.Going) return 1f; float k = Mathf.InverseLerp(1.6f, BurstAt, ActTime); return 1f + 0.13f * k * k + 0.012f * k * Mathf.Sin(ActTime * 26f); }

        // ---- every frame ----

        internal static void Tick()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (phase == Off || dt <= 0f) return;
            if (!PhotonNetwork.InRoom) { Remove(); return; }
            if (Games.Host && Here) Lead(dt); else if (Here && Time.time - heard > 12f) { Remove(); return; }
            if (phase == Over && (passage.Going ? passage.Gone : Time.time - phaseAt > GoneAt)) { Remove(); return; }
            if (phase == Off || !Build()) return;
            var pm = PlayerManager.instance;
            bool have = pm != null && pm.centerEyeAnchor != null;
            if (Vector3.Distance(shown, pos) > 60f) shown = pos;
            shown = Vector3.Lerp(shown, pos, 1f - Mathf.Exp(-6f * dt));
            syaw = Mathf.LerpAngle(syaw, yaw, 1f - Mathf.Exp(-5f * dt));
            if (phase == Coming && passage.New) { if (Time.time - phaseAt < 1.5f) passage.Come(shown); }
            // he rears up at the wall: all of him turns about his hips. And he never lies still: he throws himself about
            float wantLean = Grips ? LeanFor(pos.y) : 0f, wild = phase != Fight || IsDown || act == Up || act == Rise || act == Falls ? 0f : (Raging ? 2.6f : Mad ? 1.9f : 1.2f) * (Grips ? 1.5f : 1f), since = Time.time - phaseAt, late = since - shakeT;
            float now_ = shakeT = Mathf.Abs(late) > 1f ? since : shakeT + dt + late * Mathf.Min(1f, 2f * dt);      // the clock of the fight, the same for everyone: so he is thrown about the same way on every screen
            lean = Mathf.MoveTowards(lean, wantLean, (wantLean > lean ? 28f : 70f) * dt); shake = Mathf.MoveTowards(shake, wild, 3f * dt);
            float tilt = lean + (lean > 20f ? BashLean(Time.time - bashAt) : 0f);
            var turn = Quaternion.Euler(0f, syaw, 0f); var hip = new Vector3(0f, HipHigh, -HipBack);
            var up_ = Quaternion.Euler(-tilt + shake * 0.5f * (Mathf.Sin(now_ * 3.7f + 0.5f) + 0.5f * Mathf.Sin(now_ * 7.9f)), 0f, shake * (Mathf.Sin(now_ * 2.9f) + 0.6f * Mathf.Sin(now_ * 6.3f + 1.3f)));
            root.transform.SetPositionAndRotation(shown, turn);
            root.transform.localScale = Vector3.one * (burst ? 0.001f : passage.Size(-1f, GoneAt) * Swells());
            if (!burst) passage.Steam(bone, shown, -1f, GoneAt);
            Pose(dt);
            var hips = bone[key[Hips]]; hips.localRotation = up_ * hips.localRotation; hips.localPosition = hip + up_ * (hips.localPosition - hip);
            life.Move(root.transform, bone, parent, restTurn, key[Chest], key[Neck], key[Head], Eyes_(), act < 0 || act >= SweepL && act <= SlamR && ActTime < 1f ? 0.7f : act == Up ? 0.4f : 0f, act < 0 ? 0.35f : 0.08f, 4f, dt);
            if (tilt > 0.5f) { var back = turn * Quaternion.Inverse(up_) * Quaternion.Inverse(turn); bone[key[LUpLeg]].rotation = back * bone[key[LUpLeg]].rotation; bone[key[RUpLeg]].rotation = back * bone[key[RUpLeg]].rotation; }      // his legs stay on the ground
            Looks(dt);
            Broke(dt);
            if (phase == Off) return;
            AtWall(have && !Gym.Inside, have ? pm.centerEyeAnchor.transform.position : Vector3.zero);
            BarrelsShown(pm);
            var me = have ? pm.centerEyeAnchor.transform.position : Vector3.zero;
            Stones(me, have && !Gym.Inside, dt); Waves(me, have && !Gym.Inside);
            if (shoved.magnitude > 0.5f && have && !Gym.Inside) { Bits.Push(shoved * dt); shoved *= Mathf.Exp(-2.4f * dt); } else shoved = Vector3.zero;
            says.Follow(bone[key[Head]].position);
            if (!have || Gym.Inside) return;
            Catches(me, dt);
            if (Here && root != null) Hands(pm, dt);
            if (Here && root != null) Blades(pm);
        }
        /// <summary>The wall, on this machine: whole while he is outside, open from then on, also for who comes later. And he looks as he feels.</summary>
        private static void Broke(float dt)
        {
            if (IsOuter) { Breach.Ready(); if (Grips) seenHold = true; }
            if (!IsInner) return;
            if (!Breach.Is(Breach.Side))
            {
                Breach.Open(Breach.Side, seenHold); Tinted(true);
                if (seenHold) { Boom(Breach.At(Breach.Side) + Vector3.up * 10f, 1.5f); waves.Add(new Wave { At = Breach.At(Breach.Side) - Breach.Out(Breach.Side) * 30f, Born = Time.time, Far = 150f }); Bits.Buzz(true, 1f, 0.6f); Bits.Buzz(false, 1f, 0.6f); }
            }
            if (phase != Fight || Time.time < nextBurn) return;
            nextBurn = Time.time + 0.14f;                            // open wounds that glow and smoke
            var c = caps[Rolls(caps.Length)]; var p = bone[c.Bone].TransformPoint(Vector3.Lerp(c.A, c.B, UnityEngine.Random.value)) + UnityEngine.Random.onUnitSphere * c.R * 0.9f;
            Air.Add(Air.Glow, true, p, Vector3.zero, 0.5f, 9f, 15f, 0f, 0f, 0f, new Color32(0xFF, 0x6A, 0x20, 0x90));
            if (Rolls(2) == 0) Air.Fire(p, Vector3.up * 6f, UnityEngine.Random.Range(2.5f, 5f), 0.7f); else Air.Smoke(p, Vector3.up * 9f, 13f, 2f, Dark);
        }
        /// <summary>After the wall his skin is red and burnt.</summary>
        private static void Tinted(bool on)
        {
            foreach (var m in looks[kind]) if (m != null) foreach (var p in new[] { "_Color", "_BaseColor" }) if (m.HasProperty(p)) m.SetColor(p, on ? new Color(1f, 0.72f, 0.62f) : Color.white);
        }
        /// <summary>For the host: every house around him.</summary>
        private static void Razes(float far)
        {
            if (!Games.Host) return;
            for (int i = 0; i < 9; i++) Ruins.Smash(shown + Vector3.up * 4f, far * (i + 1) / 9f, 8);
        }
        /// <summary>He is beaten: he shakes, glows brighter and brighter, and bursts into hot pieces.</summary>
        private static void Bursts()
        {
            float t = ActTime, k = Mathf.InverseLerp(0.6f, BurstAt, t);
            if (Cue(0, 0.1f)) Sfx.Play("ignite", Body(0.6f), 1f, 320f, 0.4f);
            if (Cue(1, 3.4f)) { Sfx.Play("ignite", Body(0.6f), 1f, 400f, 0.3f); Speaks(VRoar); }
            if (t < BurstAt && Time.time > nextPuff)
            {
                nextPuff = Time.time + 0.1f;
                Air.Add(Air.Glow, true, Body(UnityEngine.Random.Range(0f, 1.1f)), Vector3.zero, 0.45f, 16f + 62f * k, 12f + 54f * k, 0f, 0f, 0f, new Color32(0xFF, (byte)(0x78 + 0x60 * k), 0x28, (byte)(50 + 175 * k)));
                if (k > 0.3f) Cloud(2);
                if (k > 0.5f) { Bits.Buzz(true, 0.4f * k, 0.09f); Bits.Buzz(false, 0.4f * k, 0.09f); }
            }
            if (burst || t < BurstAt) return;
            burst = true;
            if (t > BurstAt + 1f) return;                            // somebody who came later
            var at = Body(0.5f); at.y = shown.y;
            Boom(at, Hard ? 3.6f : 2.8f); Boom(at + Ahead(syaw) * 32f, 1.6f); Boom(at - Ahead(syaw) * 32f, 1.4f);
            Sfx.Play("rodrburst", at, 1f, 500f, 1f); Razes(Hard ? 150f : 110f);
            for (int i = 0; i < 26; i++) { var p = Body(UnityEngine.Random.value) + UnityEngine.Random.insideUnitSphere * 9f; Splits(p, UnityEngine.Random.insideUnitSphere * 34f + Vector3.up * UnityEngine.Random.Range(14f, 36f), UnityEngine.Random.Range(1.6f, 6f), true); }
        }
        private static void Looks(float dt)
        {
            if (act == Arise && Cue(0, 0f)) { Boom(shown, phase == Coming ? 1.8f : 0.7f); if (phase == Coming) { Razes(70f); int n = Detail.Much(26); for (int i = 0; i < n; i++) Air.Smoke(shown + Ahead(syaw) * UnityEngine.Random.Range(-50f, 60f) + Quaternion.Euler(0f, syaw + 90f, 0f) * Vector3.forward * UnityEngine.Random.Range(-34f, 34f) + Vector3.up * UnityEngine.Random.Range(3f, 34f), Vector3.up * 5f, UnityEngine.Random.Range(26f, 44f), 3.6f, i % 3 == 0 ? Dark : White); } }
            if (act == Arise && Cue(1, 3.3f)) Speaks(VRoar);
            if (act == Killed) { Bursts(); if (burst) return; }
            if (act == Steam) { if (Cue(0, 0.5f)) Sfx.Play("ignite", Body(0.6f), 1f, 240f, 0.6f); if (Cue(1, SteamFrom)) { Cloud(30); Sfx.Play("bosssteam", Body(0.6f), 1f, 260f, 0.7f); } }
            if (act == Roar && ActTime > 1.25f && ActTime < 2.8f && Time.time > nextFire) { nextFire = Time.time + 0.07f; var d = Quaternion.Euler(UnityEngine.Random.Range(-14f, 14f), UnityEngine.Random.Range(-30f, 30f), 0f) * Ahead(0f); d = Quaternion.Euler(0f, syaw, 0f) * d; var p = bone[key[Head]].position + Ahead(syaw) * 6f; Air.Smoke(p, d * 52f, 12f, 1.5f, Warm_); if (Rolls(3) == 0) Air.Fire(p, d * 34f, 6f, 0.7f); }
            if (act == Rise && Cue(0, 1.27f)) Hits(LHand, 0.8f); if (act == Rise && Cue(1, 1.77f)) Hits(RHand, 0.8f);
            if (Shows && Time.time > nextPuff) { nextPuff = Time.time + 0.16f; Air.Add(Air.Glow, true, Glows(), Vector3.zero, 0.4f, 34f, 27f, 0f, 0f, 0f, new Color32(0xFF, 0x8C, 0x30, 0x66)); Cloud(1); }      // this is where to hit
            if (act == Falls && Cue(0, FallsAt) || act == Down && Cue(0, 1.5f))
            {
                bool all = act == Falls; var p = Body(0.6f); p.y = shown.y + 0.5f;
                Sfx.Play("coloslam1", p, 1f, 320f, all ? 0.62f : 0.8f); Sfx.Play("rumble", p, 1f, 320f, 0.7f);
                for (int i = 0; i < 3; i++) { var q = p + Ahead(syaw) * (i * 32f - 30f); Dust(q, all ? 40f : 24f, 14); if (all) { Ape.Torn(q, 2.4f); Debris(q, 10, 20f); if (Games.Host) { Ruins.Smash(q + Vector3.up * 3f, 32f, 8); Ruins.Smash(q + Vector3.up * 3f, 52f, 8); } } }
                waves.Add(new Wave { At = p, Born = Time.time, Far = all ? 150f : 70f, Hit = !all });
                if (all) Rain(p + Vector3.up * 5f, shown + Ahead(syaw) * 70f, 85f, Mad ? 14 : 10, 7f);
            }
            for (int i = 0; i < Blows.Length; i++)
            {
                var b = Blows[i];
                if (b.Move != act) continue;
                int n = 8 + i;
                var p = bone[key[b.With]].position;
                if (Cue(n, Mathf.Max(0f, b.From - 0.2f))) Sfx.Play("coloswing", p, 1f, 170f, UnityEngine.Random.Range(0.85f, 1.1f));
                if (b.Down > 0f && Cue(n + 12, b.Down)) { p.y = shown.y + 0.5f; Ape.Torn(p, 1.6f); Sfx.Play(Rolls(2) == 0 ? "coloslam1" : "coloslam2", p, 1f, 220f, UnityEngine.Random.Range(0.9f, 1.1f)); Dust(p, 26f, 14); Debris(p, 14, 17f); if (Games.Host) Ruins.Smash(p + Vector3.up * 2f, 14f, 8);
                    waves.Add(new Wave { At = p, Born = Time.time, Far = 105f });       // a wave over the ground, and rocks that rain down
                    var aim = hunting && Place(target, out var h) && Flat(h, p) < 90f ? Vector3.Lerp(p, h, 0.75f) : p;
                    Rain(p + Vector3.up * 3f, aim, 46f, Mad ? 9 : 6, 6f); }
                else if (b.Down <= 0f && Games.Host && ActTime > b.From && ActTime < b.To && p.y < shown.y + 25f && Rolls(5) == 0) Ruins.Smash(p, 10f, 5);
            }
            if ((act == SweepL || act == SweepR) && Cue(29, 1.6f)) { var p = bone[key[act == SweepL ? LHand : RHand]].position; Rain(p, shown + Ahead(syaw) * 125f, 45f, Mad ? 8 : 6, 7f); }      // half a street flies
            if (Steams)
            {
                if (Time.time > nextPuff) { nextPuff = Time.time + 0.07f; Cloud(9); }
                if (Time.time > hissAt) { hissAt = Time.time + 1.1f; Sfx.Play("flame", Body(0.7f), 1f, 220f, 0.55f); }
            }
            else if (Time.time > nextPuff) { nextPuff = Time.time + (IsDown ? 0.8f : 0.3f); Cloud(1); }      // he always steams a little
            if (!IsDown && act != Roar && Time.time > nextFire)       // what is before his face catches fire
            {
                nextFire = Time.time + 0.22f; var f = bone[key[Head]].position + Ahead(syaw) * UnityEngine.Random.Range(4f, 17f) + Quaternion.Euler(0f, syaw + 90f, 0f) * Vector3.forward * UnityEngine.Random.Range(-11f, 11f);
                if (f.y < shown.y + 45f) { f.y = shown.y + 0.6f; Air.Fire(f, Vector3.up * 3f, UnityEngine.Random.Range(2.5f, 5f), 0.9f); }
            }
            if (Games.Host && Here && act < 0 && (flags & Walks) != 0 && Time.time > nextPath) { nextPath = Time.time + 0.7f; for (int i = 0; i < 3; i++) Ruins.Smash(shown + Ahead(yaw) * (i * 30f - 25f) + Vector3.up * 4f, 23f, 6); }      // he crushes what he drags himself over
            if (playing == Walk || playing == Turn) { Lands(LHand, ref wasUpL); Lands(RHand, ref wasUpR); }      // his hands
        }
        /// <summary>A hand comes down while he crawls.</summary>
        private static void Lands(int hand, ref bool wasUp)
        {
            float y = bone[key[hand]].position.y - shown.y;
            if (y > 7f) wasUp = true; else if (wasUp && y < 4.3f) { wasUp = false; Hits(hand, playing == Walk ? 1f : 0.7f); }
        }
        private static void Hits(int hand, float loud)
        {
            var p = bone[key[hand]].position; p.y = shown.y + 0.3f;
            Sfx.Play(hand == LHand ? "colostep1" : "colostep2", p, loud, 190f, UnityEngine.Random.Range(0.8f, 0.95f)); if (playing == Walk) Sfx.Play("rodrdrag", Body(0.4f), loud, 150f, UnityEngine.Random.Range(0.9f, 1.08f));
            Dust(p, 15f, 8); if (Games.Host) Ruins.Smash(p + Vector3.up * 3f, 12f, 6);
        }
    }
}
