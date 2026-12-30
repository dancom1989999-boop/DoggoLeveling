// The Attack Titan: the model out of the menu of Attack on Quest 0.3.1, with the moves the game's own titans had in that version. They were made by the makers of Attack on
// Quest and are used here with their permission ("Mini, Attack on Quest", 29 December 2026) and with credit to them. They are not ours.
// All of it is inside the mod (art/eren.pak, art/eren_*.jpg and two sounds in art/sounds.pak, made by tools/attack.py of the Quest version), so the version of the game does not matter.
// A boxer: he walks or runs up to you and hits with fists and feet. Cut one leg enough and he goes down; then his nape counts three times.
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
        internal const int Rest = 0, Guard = 1, Walk = 2, Run = 3, Limp = 4, Hook = 5, Heel = 6, Spin = 7, Jump = 8, Stomp = 9, Sweep = 10, Roar = 11, Downed = 12, Killed = 13;
        private const int Off = 0, Coming = 1, One = 2, Angry = 3, Two = 4, Over = 5;
        private const int VRoar = 0, VHurt = 1, VKill = 2, VBreak = 3;
        private const int Limps = 1, Runs = 2;                       // what else the host says about how he goes

        // ---- the numbers, the same as in eren.c ----
        private const float Health = 12000f, AngryAt = 0.5f, CoversAt = 0.25f, CutsOff = 1000f, Adds = 2500f, LegsRest = 10f, Cooldown = 3.2f, CooldownAngry = 2.2f, SeesFar = 120f, Forgets = 250f, NearStop = 9f;
        private const float Stays = 3.6f, StaysFor = 2.5f, ShockAt = 1f, ShockWide = 9f, BlowWide = 0.9f;
        private static readonly float[] Lasts = { 0f, 0f, 0f, 0f, 0f, 1.5f, 1.9f, 1.7f, 3f, 2.2f, 3.6f, 4f, 8.5f, 1e9f };
        private static readonly float[] Into = { 0.4f, 0.3f, 0.35f, 0.35f, 0.5f, 0.15f, 0.15f, 0.15f, 0.2f, 0.2f, 0.15f, 0.4f, 0.25f, 0.3f };
        private static readonly float[] Speed = { 0f, 0f, 9.85f, 28f, 8.5f };
        private static float Rate(int m) => m == Run ? 0.757f : 1f;
        private struct Blow { internal int Move, A, B; internal float From, To; internal Blow(int m, int a, int b, float f, float t) { Move = m; A = a; B = b; From = f; To = t; } }
        // what of him hits you in each blow (numbers of the touch shapes), from when to when
        private static readonly Blow[] Blows =
        {
            new Blow(Hook, 7, 8, 0.33f, 0.85f), new Blow(Heel, 3, 4, 0.75f, 1.25f), new Blow(Spin, 3, 4, 0.5f, 1.1f), new Blow(Jump, 3, 4, 1.45f, 2.05f), new Blow(Jump, 0, 1, 1.45f, 2.05f),
            new Blow(Stomp, 3, 4, 0.8f, 1.1f), new Blow(Sweep, 0, 1, 0.35f, 1.85f)
        };
        private static readonly string[] Files = { "erenroar", "erenroar", "erenroar", "erenbreak" };
        private static readonly float[] Pitch = { 1f, 1.3f, 1.12f, 1f }, Loud = { 1f, 0.6f, 0.8f, 1f };

        // ---- what is in the pack ----
        private sealed class Move { internal int Frames; internal float Ends; internal bool Loop; internal Vector3[] Hip; internal float[] Goes; internal Quaternion[] Turn; }
        private sealed class Cap { internal int Bone, Limb; internal Vector3 A, B; internal float R; }
        private const int Parts = 3;                                 // his body, his face, his hair
        private const int Hips = 0, Head = 1, LHand = 6, LLeg = 10, RLeg = 11, LFoot = 12, RFoot = 13, Chest = 14, Neck = 15;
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
                    o.Hip = new Vector3[o.Frames]; o.Goes = new float[o.Frames]; o.Turn = new Quaternion[o.Frames * bones];
                    for (int f = 0; f < o.Frames; f++)
                    {
                        o.Hip[f] = V3(r); r.ReadSingle();
                        o.Goes[f] = r.ReadSingle();                  // how far this move has carried him by now
                        for (int i = 0; i < bones; i++) o.Turn[f * bones + i] = new Quaternion(r.ReadInt16() / 32767f, r.ReadInt16() / 32767f, r.ReadInt16() / 32767f, r.ReadInt16() / 32767f);
                    }
                }
                int n = r.ReadInt32();
                var v = new Vector3[n]; var no = new Vector3[n]; var u = new Vector2[n]; var ta = new Vector4[n]; var w = new BoneWeight[n];
                for (int i = 0; i < n; i++)
                {
                    v[i] = V3(r); no[i] = V3(r); u[i] = new Vector2(r.ReadSingle(), r.ReadSingle()); ta[i] = new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    var x = new BoneWeight { boneIndex0 = r.ReadByte(), boneIndex1 = r.ReadByte(), boneIndex2 = r.ReadByte(), boneIndex3 = r.ReadByte() };
                    x.weight0 = r.ReadByte() / 255f; x.weight1 = r.ReadByte() / 255f; x.weight2 = r.ReadByte() / 255f; x.weight3 = r.ReadByte() / 255f;
                    w[i] = x;
                }
                var bind = new Matrix4x4[bones];
                for (int i = 0; i < bones; i++) { var m = Matrix4x4.identity; for (int a = 0; a < 3; a++) for (int c = 0; c < 4; c++) m[a, c] = r.ReadSingle(); bind[i] = m; }
                mesh = new Mesh { name = "DoggoLeveling_AttackTitan", hideFlags = HideFlags.HideAndDontSave, vertices = v, normals = no, uv = u, tangents = ta, boneWeights = w, bindposes = bind, subMeshCount = Parts };
                for (int k = 0; k < Parts; k++) { var t = new int[r.ReadInt32()]; for (int i = 0; i < t.Length; i++) t[i] = r.ReadUInt16(); if (t.Length % 2 == 1) r.ReadUInt16(); mesh.SetTriangles(t, k); }
            }
            return read = true;
        }

        private static readonly Material[] looks = new Material[Parts];
        private static readonly string[] Pictures = { "eren_body.jpg", "eren_face.jpg", "eren_hair.jpg" }, Bumps = { "eren_body_n.jpg", "eren_face_n.jpg", null };
        /// <summary>The same materials as the original: the game's lit shader with his picture and its bumps, so the light of the map falls on him like on the other titans.</summary>
        private static bool Painted()
        {
            for (int i = 0; i < Parts; i++)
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
                    m.SetFloat("_Glossiness", i == 2 ? 0.15f : 0.4f); m.SetFloat("_Metallic", 0f);
                }
                looks[i] = m;
            }
            return true;
        }

        // ---- how it stands ----
        private static int phase, act = -1, flags, target = -1, cues;
        private static float phaseAt, actAt, health, most, part01, yaw, heard, nextSend, nextFull, quiet, nextAttack, nextTarget, nextWay, lastHurt, legsSafe, nextGrunt;
        private static Vector3 pos, home, way;                       // what the host says
        private static bool walking, hunting, leads, soon;
        private static readonly float[] worn = new float[2];
        // what I see
        private static GameObject root; private static Transform[] bone; private static AudioSource mouthpiece, voice;
        private static Vector3 shown, hipWas, hipNow; private static float syaw, moveTime, blendAt, blendFor, oldTime, headWeight, safeUntil, nextThrown, nextSteam;
        private static int playing = -1, before = -1, stepped, voiceNow = -1;
        private static Quaternion[] was, now;

        internal static bool Here => phase > Off && phase < Over;
        internal static Vector3 At => shown;
        internal static bool Is(Collider c) => root != null && c != null && c.transform.IsChildOf(root.transform);
        private static int Me => PhotonNetwork.InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : 1;
        private static bool Fights => phase == One || phase == Two;
        private static bool IsDown => act == Downed;
        private static float Quick => (Frost.Hard ? 1.2f : 1f) * (phase == Two ? 1.15f : 1f);
        private static float YawOf(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
        private static Vector3 Ahead(float y) => Quaternion.Euler(0f, y, 0f) * Vector3.forward;
        private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        private static Vector3 Nape => bone[key[Neck]].TransformPoint(napeAt);
        /// <summary>Where a move is after this long: when he is down he stays there for a while.</summary>
        private static float ClockOf(int m, float t) => m != Downed ? t * Rate(m) : t < Stays ? t : t < Stays + StaysFor ? Stays : t - StaysFor;

        internal static void Clear() { phase = Off; act = playing = voiceNow = -1; flags = 0; root = null; bone = null; leads = hunting = walking = false; }      // a new level: the objects are gone
        private static void Remove()
        {
            if (root != null) Object.Destroy(root);
            if (voiceNow >= 0) Sfx.Stop(voice, Files[voiceNow]);
            Clear();
            quiet = Time.time + 2f;                                  // late messages must not bring him back
        }

        internal static string Status()
        {
            if (phase == Coming) return "The Attack Titan is coming!";
            if (phase == Angry) return "The Attack Titan is angry now!";
            if (!Fights) return "He is not here.";
            return $"Attack Titan: {Mathf.CeilToInt(100f * part01)}% health left. " + (IsDown ? "He is down! Cut his nape!" : (flags & Limps) != 0 ? "He covers his nape. Cut his legs!" : "Cut his legs until he falls.");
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
            Ways.Mine = Is; Ways.Clear();
            most = health = Health * Frost.Size();
            part01 = 1f; target = -1; lastHurt = -100f; nextWay = legsSafe = 0f;
            worn[0] = worn[1] = 0f;
            nextAttack = Time.time + 6f;
            Next(Coming);
            Do(Roar);
            Tell(true);
            Link.Announce("Lightning! The Attack Titan is here!");
        }

        internal static void Dismiss()
        {
            if (!Games.Host || phase == Off) return;
            Link.SendOwn("eren", 2, 0);
            Escapes();
        }
        private static void Escapes()
        {
            Ape.Thunder(shown);
            if (Here) Plugin.Show("The Attack Titan is leaving!");
            Remove();
        }

        internal static void Weaken(int percent)
        {
            if (!Games.Host || !Fights) { Plugin.Say("Not now: he can't be hurt", true); return; }
            health = Mathf.Max(1f, health * (100 - Mathf.Clamp(percent, 0, 99)) / 100f);
            part01 = health / most; soon = true;
            Plugin.Say($"The Attack Titan lost {percent}% of his health");
        }

        /// <summary>The host tells him what to do: one of his blows, or -1 = come to me.</summary>
        internal static void Order(int what)
        {
            if (!Games.Host || !Fights || IsDown) { Plugin.Say("Not now: he can't do that", true); return; }
            target = Me; hunting = true; nextTarget = Time.time + 15f;
            if (what < 0) { Say(VRoar); Plugin.Say("He is coming for you"); soon = true; return; }
            if (act >= 0) { Plugin.Say("Wait until he is done", true); return; }
            nextAttack = Time.time + Cooldown + 2f;
            Do(what);
        }

        // ---- the host ----

        private static void Next(int to) { phase = to; phaseAt = Time.time; soon = true; }
        private static void Do(int what) { act = what; actAt = Time.time; cues = 0; soon = true; }
        private static void Say(int what) { Link.SendOwn("eren", 3, what); Speaks(what); }
        private static void Tell(bool sure)
        {
            float t = Time.time;
            soon = false;
            nextSend = t + 0.125f;
            heard = t;
            var f = new[] { phase, pos.x, pos.y, pos.z, yaw, act, act >= 0 ? t - actAt : 0f, part01, flags, hunting ? target : -1, walking ? 1f : 0f, 0f, t - phaseAt, most };
            if (sure) Link.SendOwn("eren", 0, f); else Link.SendFast("eren", 0, f);
        }

        private static void Lead(float dt)
        {
            float t = Time.time;
            if (!leads) { leads = true; health = part01 * most; home = pos; nextAttack = t + 3f; legsSafe = 0f; Ways.Mine = Is; Ways.Clear(); }      // the old host has left: I go on from what I have seen
            if (act >= 0) Carry(dt);
            if (act >= 0 && t - actAt > Lasts[act]) { if (act == Downed) { legsSafe = t + LegsRest; nextAttack = t + 1.5f; } act = -1; soon = true; }
            if (phase == Coming) { if (t - phaseAt > 4.2f) Next(One); }
            else if (phase == Angry) { walking = false; if (act < 0) { Next(Two); nextAttack = t + 1f; } }
            else if (Fights) Hunt(t, dt);
            pos.y = Mathf.MoveTowards(pos.y, Frost.Ground(pos, pos.y), 12f * dt);
            if (t > nextFull) { nextFull = t + 3f; Tell(true); }
            else if (t > nextSend || soon) Tell(soon);
        }

        /// <summary>A blow takes him along.</summary>
        private static void Carry(float dt)
        {
            float b = Time.time - actAt, a = Mathf.Max(0f, b - dt), d = Gone(act, ClockOf(act, b)) - Gone(act, ClockOf(act, a));
            if (d > 1e-4f) pos = Ways.Step(pos, pos + Ahead(yaw) * d);
        }
        private static float Gone(int m, float time)
        {
            var o = moves[m];
            float f = Mathf.Clamp(time * fps, 0f, o.Frames - 1.001f);
            int a = (int)f;
            return Mathf.Lerp(o.Goes[a], o.Goes[a + 1], f - a);
        }
        private static int Rolls(int n) => UnityEngine.Random.Range(0, n);

        /// <summary>Which blow is right for somebody there. -1 = none, he has to come closer.</summary>
        private static int BlowFor(float far, float high, float side)
        {
            if (far < 8f && high < 7f) return Mathf.Abs(side) < 60f && Rolls(3) != 0 ? Stomp : Sweep;
            if (Mathf.Abs(side) > 40f) return far < 11f && high < 6f ? Sweep : -1;
            if (far < 17f) return high < 6f ? (Rolls(2) != 0 ? Stomp : Sweep) : Rolls(3) == 0 ? Hook : Rolls(2) != 0 ? Heel : Spin;
            if (far < 21f) return Rolls(2) != 0 ? Spin : Heel;
            if (far < 34f && high < 28f && (flags & Limps) == 0) return Jump;
            return -1;
        }

        private static void Hunt(float t, float dt)
        {
            walking = false;
            if (t > nextTarget)
            {
                nextTarget = t + 1f;
                float whole = Health * Frost.Size();
                if (health > 0f && Mathf.Abs(whole - most) > 1f) { health = Mathf.Max(1f, health * whole / most); most = whole; soon = true; }      // someone came or left
                target = -1;
                float near = 1e9f;
                foreach (var kv in Games.Places())
                {
                    if (!Frost.Sees(PhotonNetwork.CurrentRoom.GetPlayer(kv.Key)) || Gym.Contains(kv.Value) || kv.Key == Me && StaticVariables.killed) continue;
                    if (Flat(kv.Value, pos) < near) { near = Flat(kv.Value, pos); target = kv.Key; }
                }
            }
            var head = Vector3.zero; Vector3 to;
            bool have = target >= 0 && Place(target, out head), around = false;
            int had = flags;
            float far = have ? Flat(head, pos) : 1e9f, turn = Titans.BossTurn * (phase == Two ? 1.6f : 1.3f), side = have ? Mathf.DeltaAngle(yaw, YawOf(head - pos)) : 0f;
            if (hunting) { if (far > Forgets && t > lastHurt + 10f) hunting = false; }
            else if (have && (far < SeesFar && (t - phaseAt < 6f || Mathf.Abs(side) < 90f) || t < lastHurt + 3f)) { hunting = true; nextAttack = Mathf.Max(nextAttack, t + 1.5f); }
            if (IsDown) return;
            flags = phase == Two && part01 < CoversAt ? Limps : 0;
            if (hunting && have)
            {
                to = head;
                bool aims = act < 0 || (act == Hook || act == Heel || act == Spin) && t - actAt < 0.35f || act == Jump && t - actAt < 1.2f || act == Stomp && t - actAt < 0.5f;
                if (aims && far > 3f) yaw = Mathf.MoveTowardsAngle(yaw, act < 0 && far > 34f ? Ways.Steer(pos, Ways.Corner(0, pos, head), out around) : YawOf(head - pos), turn * dt);
                if (act < 0 && t > nextAttack)
                {
                    int b = BlowFor(far, head.y - 1.6f - pos.y, side);
                    if (b >= 0) { nextAttack = t + Lasts[b] + (phase == Two ? CooldownAngry : Cooldown) / Quick; Do(b); return; }
                }
                if ((flags & Limps) == 0 && (far > 40f || (had & Runs) != 0 && far > 24f)) flags |= Runs;
            }
            else
            {
                if (t > nextWay) { nextWay = t + 20f; way = home + new Vector3(UnityEngine.Random.Range(-100f, 100f), 0f, UnityEngine.Random.Range(-100f, 100f)); }
                to = way; far = Flat(to, pos);
                if (act < 0 && far > NearStop) yaw = Mathf.MoveTowardsAngle(yaw, Ways.Steer(pos, Ways.Corner(0, pos, to), out around), turn * dt);
            }
            if (act >= 0 || far < NearStop) return;
            if (Mathf.Abs(Mathf.DeltaAngle(yaw, Ways.Steer(pos, Ways.Corner(0, pos, to), out around))) > (around ? 30f : 60f)) return;      // first he turns around
            walking = true;
            float step = Mathf.Min(Speed[Gait()] * Quick, far - NearStop + 2f) * dt;
            pos = Forest.Around(Ways.Step(pos, pos + Ahead(yaw) * step), to, 3.5f, step);          // not through walls, and around the new trees and houses
        }

        /// <summary>How much a cut into his nape counts now.</summary>
        private static int NapeTimes => IsDown ? 3 : (flags & Limps) != 0 ? 1 : 2;

        /// <summary>Somebody hit him. limb: 0 1 his legs, 2 his nape, -1 the rest. As much as you can do: there is no limit.</summary>
        private static void Damage(int limb, float amount)
        {
            float t = Time.time;
            if (!Fights || !(amount > 0f) || limb > 2) return;
            lastHurt = t;
            health -= limb == 2 ? amount * NapeTimes : amount;
            part01 = Mathf.Max(0f, health / most);
            soon = true;
            if (health <= 0f)
            {
                Next(Over);
                Do(Killed);
                Tell(true);
                Link.Announce("The Attack Titan is beaten!");
                Won();
                return;
            }
            if (phase == One && part01 < AngryAt)
            {
                walking = false; worn[0] = worn[1] = 0f;
                Next(Angry);
                Do(Roar);
                Link.Announce("The Attack Titan is angry! He is faster now");
                return;
            }
            if (limb >= 0 && limb < 2 && !IsDown && t > legsSafe)
            {
                worn[limb] += amount;
                if (amount >= CutsOff || worn[limb] >= Adds) { worn[0] = worn[1] = 0f; walking = false; Do(Downed); Say(VBreak); return; }
            }
            if (t > nextGrunt) { nextGrunt = t + 6f; Say(VHurt); }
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

        // ---- messages ----

        private static bool Fine(Vector3 v) => v.sqrMagnitude < 1e10f;

        internal static bool Message(PunPlayer who, string what, object[] d)
        {
            if (what != "eren") return false;
            if (d.Length < 3 || !(d[1] is int op)) return true;
            if (op == 0)
            {
                if (!who.IsMasterClient || Games.Host || Time.time < quiet || !(d[2] is float[] f) || f.Length < 14) return true;
                foreach (float x in f) if (!(x > -1e9f && x < 1e9f)) return true;
                int p = (int)f[0], a = (int)f[5];
                if (p <= Off || p > Over || a < -1 || a >= 0 && a < Hook || a > Killed || p == Over && phase == Off) return true;
                if (!Read()) return true;
                bool dies = p == Over && phase != Over;
                pos = new Vector3(f[1], f[2], f[3]); yaw = f[4] % 360f;
                if (phase == Off) { Clear(); shown = pos; syaw = yaw; }
                float at = Time.time - Mathf.Max(0f, f[6]);
                if (a != act || a >= 0 && Mathf.Abs(at - actAt) > 0.6f) { act = a; actAt = at; cues = 0; }
                part01 = Mathf.Clamp01(f[7]); flags = (int)f[8] & 3; target = (int)f[9]; hunting = target >= 0; walking = f[10] > 0f; phaseAt = Time.time - f[12]; most = Mathf.Max(1f, f[13]);
                phase = p; heard = Time.time; leads = false;
                if (dies) Won();
            }
            else if (op == 1) { if (Games.Host && d.Length > 4 && d[2] is int limb && d[3] is float amount && d[4] is Vector3 at && Frost.Sees(who) && Fine(at) && Link.Few(who, "erenhit", 4, 0.3f)) Damage(limb, amount); }
            else if (op == 2) { if (who.IsMasterClient && !Games.Host && phase > Off) Escapes(); }
            else if (op == 3) { if (d[2] is int v && v >= 0 && v < Files.Length && phase > Off && (v == VKill || who.IsMasterClient) && Link.Ready(who, "erenvoice" + v, 1f)) Speaks(v); }
            return true;
        }

        // ---- what everyone sees and hears ----

        private static void Speaks(int what)
        {
            if (bone == null) return;
            if (voiceNow >= 0) Sfx.Stop(voice, Files[voiceNow]);
            voiceNow = what;
            voice = Sfx.Play(Files[what], bone[key[what == VBreak ? LLeg : Head]].position, Loud[what], what == VRoar ? 80f : 40f, Pitch[what]);
        }
        /// <summary>One of the game's sounds, from him. If this version does not have it, one of ours.</summary>
        private static void Sound(AudioClip clip, string ours, float volume = 1f, float pitch = 1f)
        {
            if (Sfx.Volume != null && Sfx.Volume.Value <= 0f) return;
            if (clip == null || mouthpiece == null) { Sfx.Play(ours, shown + Vector3.up * 5f, volume, 60f, pitch); return; }
            mouthpiece.PlayOneShot(clip, volume * (Sfx.Volume != null ? Sfx.Volume.Value : 1f));
        }
        private static void Dust(Vector3 p, float wide, int n) { for (int i = 0; i < n; i++) Beasts.AddBit("bdust", p + Ahead(i * 360f / n) * wide * 0.3f + Vector3.up * 0.5f, Ahead(i * 360f / n) * wide + Vector3.up, 1.2f, 1.5f, wide * 0.35f, false); }
        private static void BigDust(Vector3 at) { at.y = shown.y; if (Ape.Fx("DustParticleLarge", at, 1.5f, 12f) == null) Dust(at, 12f, 14); }
        private static bool Cue(int n, float when) { if (Time.time - actAt < when || (cues & 1 << n) != 0) return false; cues |= 1 << n; return Time.time - actAt < when + 1f; }

        private static void Won()
        {
            phaseAt = Time.time;
            Sound(Ape.DeadClip, "death", 1f, 0.8f);
            Progress.WonFrost(Stat, Name);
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
            r.bones = bone; r.rootBone = bone[key[Hips]]; r.sharedMesh = mesh; r.sharedMaterials = looks;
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

        private static int Gait() => !walking ? hunting ? Guard : Rest : (flags & Limps) != 0 ? Limp : (flags & Runs) != 0 ? Run : Walk;

        private static void Sample(int m, float time, Quaternion[] to, out Vector3 hip)
        {
            var o = moves[m];
            float f = Mathf.Clamp(time * fps, 0f, o.Frames - 1.001f);
            int a = (int)f, b = a + 1;
            hip = Vector3.Lerp(o.Hip[a], o.Hip[b], f - a);
            for (int i = 0; i < bones; i++) to[i] = Quaternion.SlerpUnclamped(o.Turn[a * bones + i], o.Turn[b * bones + i], f - a);
        }

        private static readonly float[] LandsL = { 0f, 0f, 0.5f, 0.3f, 1.2f }, LandsR = { 0f, 0f, 1.47f, 0.83f, 0.83f };
        private static void Pose(float dt)
        {
            int m = act >= 0 ? act : Gait();
            if (m != playing)                                        // the old move goes on while the new one takes over
            {
                if (playing < 0) { before = -1; blendAt = -9f; blendFor = 0.01f; }
                else
                {
                    bool still = Time.time - blendAt < blendFor;     // it had not taken over yet: from how he stands right now
                    Array.Copy(now, was, bones); hipWas = hipNow;
                    before = still || playing >= Hook ? -1 : playing; oldTime = moveTime;
                    blendFor = playing == Downed && m < Hook ? 0.6f : Into[m];
                    blendAt = Time.time;
                }
                playing = m;
                moveTime = 0f; stepped = 0;
            }
            var o = moves[m];
            float last = moveTime, mix = Mathf.Clamp01((Time.time - blendAt) / Mathf.Max(0.01f, blendFor));
            moveTime = act >= 0 ? Mathf.Min(ClockOf(m, Time.time - actAt), o.Ends) : moveTime + dt * Rate(m) * (walking ? Quick : 1f);
            if (o.Loop) { moveTime %= o.Ends; if (moveTime < last) stepped = 0; }
            if (mix < 1f && before >= 0) { oldTime = (oldTime + dt * Rate(before)) % moves[before].Ends; Sample(before, oldTime, was, out hipWas); }
            Sample(m, moveTime, now, out hipNow);
            if (mix < 1f) hipNow = Vector3.Lerp(hipWas, hipNow, mix);
            for (int i = 0; i < bones; i++) { if (mix < 1f) now[i] = Quaternion.Slerp(was[i], now[i], mix); bone[i].localRotation = now[i]; }
            bone[key[Hips]].localPosition = hipNow;
            if (act < 0 && walking)                                  // his feet: at these moments they come down
                for (int i = 0; i < 2; i++)
                    if ((stepped & 1 << i) == 0 && moveTime > (i == 0 ? LandsL : LandsR)[m])
                    {
                        stepped |= 1 << i;
                        var p = bone[key[i == 0 ? LFoot : RFoot]].position; p.y = shown.y;
                        Sound(Ape.StepClip, "step", 1f, 0.8f);
                        if (Ape.Fx("Collider_LeftFoot", p, 1f, 8f) == null) Dust(p, 4f, 4);
                    }
            var head = Vector3.zero;                                 // his head follows the one he is after
            bool have = Fights && target >= 0 && act < 0 && Place(target, out head);
            headWeight = Mathf.Lerp(headWeight, have ? 0.85f : 0f, Mathf.Min(1f, 3f * dt));
            if (!have || headWeight < 0.01f) return;
            var h = bone[key[Head]];
            var want = Vector3.RotateTowards(h.forward, (head - h.position).normalized, 0.9f, 0f);
            h.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(h.forward, want), headWeight) * h.rotation;
        }

        // ---- me ----

        private static void GotMe()
        {
            var pm = PlayerManager.instance;
            if (pm == null || Gym.Inside || StaticVariables.killed || StaticVariables.grabbed || Time.time < safeUntil || !Here) return;
            safeUntil = Time.time + 8f;
            Say(VKill);
            Plugin.Show("The Attack Titan got you");
            Records.ByBoss();
            if (pm.loadCurrentScene != null) pm.loadCurrentScene.ResetPlayer();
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

        private static void Catches(Vector3 me)
        {
            float t = Time.time - actAt;
            var feet = me + Vector3.down * 1.4f;
            if (phase == Coming && Time.time - phaseAt < 3f && Flat(me, shown) < 8f && me.y < shown.y + 24f) { GotMe(); return; }      // the lightning he comes with
            if (!Fights || act < Hook) return;
            foreach (var b in Blows)
                if (b.Move == act && t > b.From && t < b.To && (FromCap(caps[b.A], me, feet, out _) < BlowWide || FromCap(caps[b.B], me, feet, out _) < BlowWide)) { GotMe(); return; }
            if (act == Stomp && t > ShockAt && t < ShockAt + 0.25f && Flat(me, bone[key[RFoot]].position) < ShockWide && feet.y < shown.y + 3f) GotMe();      // the ground shakes
        }

        /// <summary>What of him is closest to this line: which limb (2 = his nape), how far away (0 = it touches) and where.</summary>
        private static int Closest(Vector3 a, Vector3 b, out float off, out Vector3 at)
        {
            int found = -1;
            off = 1e9f;
            at = a;
            if (bone == null) return -1;
            foreach (var c in caps) { float d = FromCap(c, a, b, out var p) - (c.Limb >= 0 ? 0.25f : 0f); if (d < off) { off = d; found = c.Limb; at = p; } }
            if (off < 1.2f) { var e = Nape; for (int i = 0; i <= 4; i++) if (Vector3.Distance(Vector3.Lerp(a, b, i * 0.25f), e) < 1.3f) { off = 0f; at = e; return 2; } }
            return found;
        }

        private static void Hurt(int limb, float amount, Vector3 at, bool blade = false)
        {
            Ape.Blood(at, 5);
            if (limb == 2 && NapeTimes > 1) Plugin.Show($"His nape! {amount:0} x {NapeTimes}"); else if (!blade) Plugin.Show($"{amount:0}");
            if (Games.Host) Damage(limb, amount); else Link.SendOwn("eren", 1, limb, amount, at);
        }

        private static void Blades(PlayerManager pm)
        {
            for (int h = 0; h < 2 && Fights; h++)
            {
                if (!Cuts.Edge(pm, h, out var edge)) continue;
                int limb = Closest(edge[0], edge[4], out float off, out var at);
                if (off > 0.35f || !Cuts.In(Cuts.Who.Ape, h)) continue;
                int force = Cuts.Force(h);
                Cuts.Done(pm, h, force, limb == 2 ? Cuts.Weak : Cuts.Armour);
                Hurt(limb, force, at, true);
            }
        }

        /// <summary>My boomerang or thunder spear came by here.</summary>
        internal static void Thrown(Vector3 p, float reach, int amount)
        {
            if (!Fights || Time.time < nextThrown) return;
            int limb = Closest(p, p, out float off, out var at);
            if (off > reach) return;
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
                Vector3 p = k == Neck ? Nape : bone[key[k]].position, w = p - start;
                if (w.magnitude > far || Vector3.Dot(w.normalized, dir) < least) continue;
                least = Vector3.Dot(w.normalized, dir);
                found = p; any = true;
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
            if (phase == Over && Time.time - phaseAt > 10f) { Remove(); return; }
            if (!Build()) return;
            var pm = PlayerManager.instance;
            bool have = pm != null && pm.centerEyeAnchor != null;
            float k = 1f - Mathf.Exp(-10f * dt);
            if (Vector3.Distance(shown, pos) > 60f) shown = pos;
            shown = Vector3.Lerp(shown, pos, k);
            syaw = Mathf.LerpAngle(syaw, yaw, k);
            root.transform.SetPositionAndRotation(shown, Quaternion.Euler(0f, syaw, 0f));
            Pose(dt);
            if (act == Roar && Cue(0, 0f))                           // he comes with lightning around him, and gets angry with it
            {
                mouthpiece.minDistance = 100f;
                Sound(Ape.ThunderClip, "rumble", 1f, 0.7f);
                Sound(Ape.BoltsClip, "blast", 1f, 0.6f);
                if (Ape.Fx("Lightning", shown + Vector3.up * 0.03f, 4f, 8f) == null) Beasts.AddBit("bolt", shown, Vector3.zero, 0.4f, 3.5f, 0.1f, false);
            }
            if (act == Roar && Cue(1, 0.9f)) Speaks(VRoar);
            if (act != Roar && mouthpiece.minDistance > 50f) mouthpiece.minDistance = 10f;
            Vector3 foot = bone[key[RFoot]].position;
            if (act == Stomp && Cue(2, ShockAt)) { Sound(Ape.FallClip, "slam", 1f, 0.9f); BigDust(foot); }
            if (act == Jump && Cue(2, 2.15f)) { Sound(Ape.FallClip, "slam", 1f, 0.8f); BigDust(shown); }
            if (act == Hook && Cue(2, 0.33f) || act == Heel && Cue(2, 0.75f) || act == Spin && Cue(2, 0.5f) || act == Sweep && Cue(2, 0.35f) || act == Jump && Cue(3, 1.4f)) Sfx.Play("throw", act == Hook ? bone[key[LHand]].position : foot, 1f, 40f, 0.6f);
            if (act == Downed && Cue(2, 1.05f)) { Sound(Ape.FallClip, "slam", 1f, 0.7f); BigDust(shown); }
            if (act == Killed && Cue(2, 2.5f)) { Sound(Ape.FallClip, "slam", 1f, 0.6f); BigDust(bone[key[Hips]].position); }
            if (Time.time > nextSteam && (phase == Over || IsDown || act == Roar || phase == Two))      // steam: all over him when he is beaten, out of his nape when it is open
            {
                nextSteam = Time.time + (phase == Over ? 0.12f : IsDown ? 0.15f : act == Roar ? 0.1f : 0.5f);
                Beasts.AddBit("bfluff", (IsDown ? Nape : bone[key[phase == Over && Rolls(2) == 0 ? Hips : Chest]].position) + UnityEngine.Random.insideUnitSphere * (IsDown ? 0.6f : 4f), Vector3.up * 5f, 2f, 1.6f, 3.5f, false);
            }
            if (voiceNow >= 0) Sfx.Follow(voice, Files[voiceNow], bone[key[voiceNow == VBreak ? LLeg : Head]].position);
            if (!Here || !have || Gym.Inside) return;
            Catches(pm.centerEyeAnchor.transform.position);
            if (root != null) Blades(pm);
        }
    }
}
