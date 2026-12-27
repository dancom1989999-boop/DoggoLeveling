// Four bosses built from simple shapes: the Monkey King, the Storm Roc, the Sand Wyrm and the Widow Queen. What they look like is in art/beasts.txt.
// The host moves the boss, picks its attacks and counts its health. Everyone with DoggoLeveling sees it, and every player's own game
// says whether that player was hit. Each has four weak spots that have to be cut first, and then one more that ends the fight.
// Also in here: the dangers on the ground and in the air that they, and the monsters of the dungeon, make.
using System;
using System.Collections.Generic;
using AoQShared;
using Photon.Pun;
using UnityEngine;
using Object = UnityEngine.Object;
using PunPlayer = Photon.Realtime.Player;

namespace DoggoLeveling
{
    internal static class Beasts
    {
        internal const int Monkey = 0, Roc = 1, Wyrm = 2, Widow = 3;
        private const int Arrive = 0, HurtAct = 1, Roar = 2, A1 = 3, A2 = 4, A3 = 5, A4 = 6, Acts = 7, Core = 4, Segs = 9;
        internal const int Tree = 1, Shot = 2, Ring = 3, Zone = 4;
        // Monkey King: slam, bananas, leap, spin.  Storm Roc: dive, feathers, lightning, gust.  Sand Wyrm: erupt, spit, circle, sinkhole.  Widow Queen: webs, pounce, stabs, poison.
        private static readonly float[][] Length =
        {
            new[] { 6.2f, 2f, 2.6f, 2.6f, 3.2f, 2.4f, 1.9f }, new[] { 4f, 6f, 2f, 3.4f, 2.6f, 3.6f, 2.6f },
            new[] { 3.8f, 5f, 2f, 3.8f, 3f, 4.2f, 3f }, new[] { 4.5f, 2.2f, 2f, 2.4f, 2.4f, 2.6f, 3f }
        };

        private sealed class Kind
        {
            internal string Name, Stat, Arrives, Guards, Hit, Open, Furious, Got, Model, Bar, Groups, SpotGroups, About;
            internal float Scale, Top, Pitch, Wide, Middle;
            internal Vector3[] Spot;                     // seen from that part's turning point, in the model's own size
            internal float[] Reach;
            internal float[] Body;                       // something for the hooks to hold on to: x y z, how wide, how high
        }

        private static readonly Kind[] kinds =
        {
            new Kind
            {
                Name = "Monkey King", Stat = "monkey", Arrives = "The Monkey King is coming! Cut the golden rings on his wrists and ankles", Guards = "golden rings left: wrists and ankles", Hit = "Ring hit!",
                Open = "His crown is open! Cut the red jewel on top of his head", Furious = "The Monkey King is furious! Two rings grew back", Got = "The Monkey King got you",
                Model = "monkey", Bar = "FFC83D", Scale = 6.5f, Top = 19f, Pitch = 0.8f, Wide = 6f, Middle = 8f, Groups = "bhlr12t", SpotGroups = "rl12h",
                Spot = new[] { new Vector3(0.17f, -0.97f, 0.41f), new Vector3(-0.17f, -0.97f, 0.41f), new Vector3(0.06f, -0.71f, 0.09f), new Vector3(-0.06f, -0.71f, 0.09f), new Vector3(0f, 0.7f, 0.06f) },
                Reach = new[] { 2.4f, 2.4f, 2.2f, 2.2f, 2f }, Body = new[] { 0f, 1.45f, 0f, 0.6f, 1.5f }
            },
            new Kind
            {
                Name = "Storm Roc", Stat = "roc", Arrives = "The Storm Roc is here! Cut its wings, its tail and its crest", Guards = "bunches of feathers left: both wings, the tail and the crest", Hit = "Feathers hit!",
                Open = "The storm stone on its back is open! Cut it", Furious = "The Storm Roc is furious! Its wings healed", Got = "The Storm Roc got you",
                Model = "roc", Bar = "6FD8FF", Scale = 5f, Top = 9f, Pitch = 1.9f, Wide = 6f, Middle = 0f, Groups = "bhlrt", SpotGroups = "rlthb",
                Spot = new[] { new Vector3(1.38f, 0f, -0.1f), new Vector3(-1.38f, 0f, -0.1f), new Vector3(0f, 0f, -0.5f), new Vector3(0f, 0.57f, 0.25f), new Vector3(0f, 0.52f, -0.1f) },
                Reach = new[] { 3.4f, 3.4f, 2.6f, 2.2f, 2f }, Body = new[] { 0f, 0f, 0f, 0.5f, 2f }
            },
            new Kind
            {
                Name = "Sand Wyrm", Stat = "wyrm", Arrives = "The Sand Wyrm is coming! Cut its four glowing plates when it comes out of the ground", Guards = "glowing plates left on its body", Hit = "Plate hit!",
                Open = "Its tail is open! Cut the purple stone at the end of it", Furious = "The Sand Wyrm is furious! Two plates grew back", Got = "The Sand Wyrm got you",
                Model = "wyrmhead", Bar = "E0A84A", Scale = 2.3f, Top = 8f, Pitch = 0.6f, Wide = 3.2f, Middle = 0f, Groups = "b", SpotGroups = "bbbbb",
                Spot = new[] { Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, new Vector3(0f, 0f, -2.3f) },
                Reach = new[] { 3f, 3f, 3f, 3f, 2.4f }, Body = new[] { 0f, 0f, 0f, 1f, 2.2f }
            },
            new Kind
            {
                Name = "Widow Queen", Stat = "widow", Arrives = "The Widow Queen is coming down! Cut her four legs with the red bands", Guards = "legs with a red band left", Hit = "Leg hit!",
                Open = "The red mark on her back is open! Cut it", Furious = "The Widow Queen is furious! Two legs grew back, and she calls her brood", Got = "The Widow Queen got you",
                Model = "spider", Bar = "E5383B", Scale = 4.5f, Top = 10f, Pitch = 1.4f, Wide = 5f, Middle = 4f, Groups = "b1234uvfg", SpotGroups = "1234b",
                Spot = new[] { new Vector3(0.475f, 0.425f, 0.337f), new Vector3(-0.475f, 0.425f, 0.337f), new Vector3(0.475f, 0.425f, 0.157f), new Vector3(-0.475f, 0.425f, 0.157f), new Vector3(0f, 1.6f, -0.88f) },
                Reach = new[] { 2.4f, 2.4f, 2.4f, 2.4f, 2.2f }, Body = new[] { 0f, 0.95f, -0.5f, 0.75f, 2.4f }
            }
        };

        private static Dictionary<string, Pet> models;
        private static int kind;
        private static Kind K => kinds[kind];

        // What the host decides, and everyone hears.
        private static bool on, raged;
        private static readonly int[] health = new int[5];
        private static readonly bool[] had = new bool[5], legShown = new bool[4];
        private static readonly HashSet<int> helped = new HashSet<int>();
        private static int act = -1, cues, seq, lastAct = -1, target = -1, want = -1;
        private static Vector3 pos, shown, aim, home, from, flat = Vector3.forward;
        private static float yaw, facing, strength = 1f, orbit, stride, gy, moved;
        private static float born, actAt, heard, nextSend, nextFull, nextAttack, nextTarget, dying, quiet, safeUntil, slowUntil, nextThrown, nextDust, nextGround, nextStep;
        private static readonly float[] nextCut = new float[2];
        private static uint rs;

        // What I see.
        private static GameObject root, bar;
        private static Transform barFill;
        private static readonly Dictionary<char, Transform> part = new Dictionary<char, Transform>();
        private static readonly GameObject[] seg = new GameObject[Segs];
        private static readonly string[] segModel = new string[Segs];
        private static readonly List<Vector3> trail = new List<Vector3>();

        internal static bool Here => on;
        internal static Vector3 At => shown;
        internal static string Name(int which) => kinds[which].Name;
        /// <summary>Stuck in a web: my running speed.</summary>
        internal static float Slow => Time.time < slowUntil ? 0.4f : 1f;
        private static int Most(int i) => Mathf.RoundToInt((i == Core ? 9000 : 1500) * strength);
        private static int GuardsLeft { get { int n = 0; for (int i = 0; i < Core; i++) if (health[i] > 0) n++; return n; } }
        private static bool Alive => on && root != null;
        private static int Me => PhotonNetwork.InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : 1;

        internal static void Init()
        {
            models = new Dictionary<string, Pet>();
            foreach (var p in Pets.Read(Pics.Lines("beasts.txt"))) models[p.Id] = p;
        }

        internal static Pet Model(string id) => models != null && id != null && models.TryGetValue(id, out var p) ? p : null;

        /// <summary>One object with the whole shape of a model in it.</summary>
        internal static GameObject Thing(string id)
        {
            var p = Model(id);
            return p != null ? Frost.Thing(p) : null;
        }

        /// <summary>A model with parts that can turn: one object for each of these groups, under one root.</summary>
        internal static GameObject Build(string id, string groups, Dictionary<char, Transform> parts)
        {
            var pet = Model(id);
            var mat = pet != null ? Pets.Paint(pet) : null;
            if (mat == null) return null;                // not ready yet
            var go = new GameObject("DoggoLeveling_" + id);
            foreach (char g in groups)
            {
                var o = new GameObject(g.ToString());
                o.transform.SetParent(go.transform, false);
                o.transform.localPosition = pet.Pivots.TryGetValue(g, out var pivot) ? pivot : Vector3.zero;
                o.AddComponent<MeshFilter>().sharedMesh = Pets.Shape(pet, g);
                o.AddComponent<MeshRenderer>().sharedMaterial = mat;
                parts[g] = o.transform;
            }
            return go;
        }

        internal static void Clear()                     // a new level: the objects are gone
        {
            on = false;
            act = -1;
            dying = 0f;
            root = bar = null;
            barFill = null;
            part.Clear(); trail.Clear(); helped.Clear(); bits.Clear(); hz.Clear();
            for (int i = 0; i < Segs; i++) { seg[i] = null; segModel[i] = null; }
        }

        internal static string Status()
        {
            int n = GuardsLeft;
            return n > 0 ? $"{K.Name}: {n} {K.Guards}. One hit from it and you are dead." : $"{K.Name}: the last weak spot is open! {health[Core] * 100 / Mathf.Max(1, Most(Core))}% health left.";
        }

        // ---- small helpers ----

        private static float Rr() { rs = unchecked(rs * 1103515245u + 12345u); return ((rs >> 16) & 0x7fff) / 32768f; }          // the same numbers on every machine
        private static void Seed(int n) { rs = unchecked((uint)(seq * 7919 + act * 104729 + n * 31337 + 12345)); }
        private static Vector3 Around(Vector3 p, float least, float most) { float a = Rr() * 2f * Mathf.PI, d = least + Rr() * (most - least); return new Vector3(p.x + Mathf.Sin(a) * d, p.y, p.z + Mathf.Cos(a) * d); }
        private static float Flat(Vector3 a, Vector3 b) => Mathf.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z));
        private static Vector3 Ahead(float turn) => Quaternion.Euler(0f, turn, 0f) * Vector3.forward;
        private static float YawOf(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
        private static Vector3 Up(Vector3 v, float y) => new Vector3(v.x, v.y + y, v.z);
        private static Quaternion Look(Vector3 v) => v.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(v) : Quaternion.identity;
        internal static float FloorAt(Vector3 p, float near) => Frost.Ground(p, near);
        private static bool Ok(Vector3 v) => v.sqrMagnitude < 1e10f;                       // false for broken numbers too
        private static bool Ok(float f) => f > -1e9f && f < 1e9f;
        private static bool Cue(int n, float when) { if (Time.time - actAt < when || (cues & (1 << n)) != 0) return false; cues |= 1 << n; Seed(n); return true; }
        private static void Turn(char g, float x, float y, float z) { if (part.TryGetValue(g, out var tr) && tr != null) tr.localRotation = Quaternion.Euler(x, y, z); }
        private static void Away(GameObject g) { if (g != null) Object.Destroy(g); }

        // ---- dust, leaves and sparks ----

        private sealed class Bit { internal GameObject Go; internal Vector3 At, Way; internal float Born, Ends, Size, Grow; internal bool Falls; }
        private static readonly List<Bit> bits = new List<Bit>();

        internal static void AddBit(string model, Vector3 where, Vector3 way, float time, float size, float grow, bool falls)
        {
            if (bits.Count >= 70) return;
            var g = Thing(model);
            if (g == null) return;
            g.transform.SetPositionAndRotation(where, UnityEngine.Random.rotation);
            g.transform.localScale = Vector3.one * size;
            bits.Add(new Bit { Go = g, At = where, Way = way, Born = Time.time, Ends = Time.time + time, Size = size, Grow = grow, Falls = falls });
        }

        private static void Burst(string model, Vector3 p, int n, float speed, float size)
        {
            for (int i = 0; i < n; i++) AddBit(model, p + UnityEngine.Random.insideUnitSphere, UnityEngine.Random.insideUnitSphere * speed + Vector3.up * (speed * 0.5f), 1.4f, UnityEngine.Random.Range(0.5f, 1f) * size, 0.02f, true);
        }

        private static void Dust(Vector3 p, float size) => AddBit("bdust", p, new Vector3(0f, 0.8f, 0f), 0.9f, size * 0.5f, size, false);

        private static void BitsTick(float dt)
        {
            for (int i = bits.Count - 1; i >= 0; i--)
            {
                var b = bits[i];
                if (b.Go == null || Time.time > b.Ends) { Away(b.Go); bits.RemoveAt(i); continue; }
                if (b.Falls) b.Way.y -= 14f * dt;
                b.At += b.Way * dt;
                float life = (Time.time - b.Born) / Mathf.Max(0.01f, b.Ends - b.Born);
                b.Go.transform.position = b.At;
                b.Go.transform.localScale = Vector3.one * (b.Falls ? b.Size * (1f - life * 0.6f) : b.Size + b.Grow * life);
            }
        }

        // ---- being hit ----

        /// <summary>fx: 0 = a boss got you, 1 = a web, 2 = something in the dungeon.</summary>
        private static void HurtMe(int fx)
        {
            var pm = PlayerManager.instance;
            if (fx == 2) { Dungeon.HitMe(); return; }
            if (pm == null || Gym.Inside || StaticVariables.killed || StaticVariables.grabbed) return;
            if (fx == 1) { if (Time.time > slowUntil) Plugin.Show("You are stuck in a web! You can hardly move"); slowUntil = Time.time + 6f; return; }
            if (Time.time < safeUntil || !on) return;
            safeUntil = Time.time + 8f;
            Plugin.Show(K.Got);
            if (pm.loadCurrentScene != null) pm.loadCurrentScene.ResetPlayer();
        }

        // ---- dangers: trees that shoot up, things that fly and burst, rings on the ground, and places you must leave ----

        private sealed class Hz { internal int Type, Fx, Phase; internal string Model, Mark; internal GameObject Go, MarkGo; internal Vector3 A, B, S; internal float T0, T1, T2, R, H; }
        private static readonly List<Hz> hz = new List<Hz>();

        internal static void Hazard(int type, string model, Vector3 a, Vector3 b, float t0, float t1, float t2, float r, float h, Vector3 scale, string mark, int fx)
        {
            if (hz.Count < 60) hz.Add(new Hz { Type = type, Model = model, Mark = mark, Fx = fx, A = a, B = b, S = scale, T0 = t0, T1 = t1, T2 = t2, R = r, H = h });
        }

        private static int Trees { get { int n = 0; foreach (var z in hz) if (z.Type == Tree && Time.time < z.T2) n++; return n; } }

        private static Hz NearestTree(Vector3 p)
        {
            Hz best = null;
            foreach (var z in hz) if (z.Type == Tree && Time.time > z.T1 + 1f && Time.time < z.T2 - 6f && (best == null || Flat(p, z.A) < Flat(p, best.A))) best = z;
            return best;
        }

        private static void ShowMark(Hz z, bool wanted, float r)
        {
            if (!wanted) { if (z.MarkGo != null) { Away(z.MarkGo); z.MarkGo = null; } return; }
            if (z.MarkGo != null || z.Mark == null) return;
            z.MarkGo = Thing(z.Mark);
            if (z.MarkGo == null) return;
            z.MarkGo.transform.position = Up(z.Type == Shot ? z.B : z.A, 0.12f);
            z.MarkGo.transform.localScale = new Vector3(r, 1f, r);
        }

        private static void RingAt(Vector3 p)
        {
            Hazard(Ring, null, p, p, Time.time, Time.time, Time.time + 1.3f, 24f, 2.6f, Vector3.one, null, 0);
            for (int i = 0; i < 12; i++) AddBit("bdust", Up(p, 0.8f), Ahead(i * 30f) * 24f, 1.3f, 2f, 3f, false);
        }

        private static void HazardsTick(Vector3 head, bool have)
        {
            float now = Time.time;
            for (int i = hz.Count - 1; i >= 0; i--)
            {
                var z = hz[i];
                float d = Flat(head, z.Type == Shot ? z.B : z.A);
                bool done = false;
                if (z.Type == Tree)
                {
                    ShowMark(z, now >= z.T0 && now < z.T1, z.R);
                    if (now < z.T1) continue;
                    if (z.Phase == 0)                    // it shoots up
                    {
                        z.Phase = 1;
                        z.Go = Thing(z.Model);
                        if (z.Go != null)
                        {
                            z.Go.transform.SetPositionAndRotation(z.A, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
                            Frost.Capsule(z.Go.transform, new Vector3(0f, 0.42f, 0f), 0.06f, 0.9f);
                        }
                        Sfx.Play("spikes", z.A, 1f, 20f, 0.6f);
                        Burst("bleaf", Up(z.A, 3f), 5, 9f, 1.2f);
                        Dust(z.A, 6f);
                    }
                    float k = Mathf.Clamp01((now - z.T1) / 0.35f), gone = Mathf.Clamp01((now - z.T2) / 1.5f);
                    if (z.Go != null) z.Go.transform.localScale = new Vector3(z.H * (1f - gone), z.H * (0.05f + 0.95f * k) * (1f - gone), z.H * (1f - gone));
                    if (have && now < z.T1 + 0.4f && d < z.R && head.y < z.A.y + z.H * 0.9f && head.y > z.A.y - 2f) HurtMe(z.Fx);
                    done = now > z.T2 + 1.5f;
                }
                else if (z.Type == Shot)
                {
                    ShowMark(z, now < z.T1, z.R);
                    if (now < z.T0) continue;
                    if (z.Phase == 0) { z.Phase = 1; z.Go = Thing(z.Model); if (z.Go != null) z.Go.transform.localScale = z.S; }
                    float k = Mathf.Clamp01((now - z.T0) / Mathf.Max(0.01f, z.T1 - z.T0));
                    Vector3 p = Up(Vector3.Lerp(z.A, z.B, k), z.H * 4f * k * (1f - k)), way = Up(z.B - z.A, z.H * 4f * (1f - 2f * k));
                    if (z.Go != null) z.Go.transform.SetPositionAndRotation(p, z.Model == "feather" ? Look(way) : Look(way) * Quaternion.Euler(now * 400f, 0f, 0f));
                    if (now < z.T1) continue;
                    if (have && Vector3.Distance(head, z.B) < z.R) HurtMe(z.Fx);
                    Sfx.Play(z.Fx == 1 ? "splat" : z.Model == "banana" ? "blast" : "slam", z.B, 1f, 14f, z.Model == "banana" ? 1.5f : 1.1f);
                    Burst(z.Model == "banana" ? "bspark" : z.Model == "brock" || z.Model == "bbone" ? "bdust" : "bfluff", Up(z.B, 1f), z.Model == "bbone" ? 2 : 6, 8f, z.R * 0.25f);
                    if (z.Model != "bbone") Dust(z.B, z.R);
                    done = true;
                }
                else if (z.Type == Ring)
                {
                    float at = z.R * (now - z.T0);
                    if (have && Mathf.Abs(d - at) < 1.7f && head.y < z.A.y + z.H && head.y > z.A.y - 3f) HurtMe(z.Fx);
                    done = now > z.T2;
                }
                else                                     // a place: marked first, then it strikes for a while
                {
                    ShowMark(z, now >= z.T0 && now < (z.Model == "bpool" ? z.T2 : z.T1), z.R);
                    if (now < z.T1) continue;
                    if (z.Phase == 0)
                    {
                        z.Phase = 1;
                        if (z.Model != null) { z.Go = Thing(z.Model); if (z.Go != null) z.Go.transform.SetPositionAndRotation(z.A, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f)); }
                        if (z.Model == "bolt") { Sfx.Play("blast", z.A, 1f, 30f, 1.8f); Burst("bspark", Up(z.A, 1f), 5, 10f, 1f); }
                        else if (z.Model == "bstab") Sfx.Play("spikes", z.A, 0.9f, 12f, 1.2f);
                        else if (z.Model == "bpool") Sfx.Play("sizzle", z.A, 0.8f, 10f, 1f);
                        else if (z.Fx == 2 && z.R < 3f) Sfx.Play("throw", z.A, 0.6f, 4f, 1.6f);
                        else { Sfx.Play("slam", z.A, 1f, 20f, 0.8f); for (int k = 0; k < 5; k++) Dust(z.A + UnityEngine.Random.insideUnitSphere * (z.R * 0.7f), z.R * 0.6f); }
                    }
                    float grow = Mathf.Clamp01((now - z.T1) / 0.15f) * Mathf.Clamp01((z.T2 - now) / 0.2f);
                    if (z.Go != null) z.Go.transform.localScale = new Vector3(z.S.x, z.S.y * (z.Model == "bolt" ? 1f : grow), z.S.z);
                    if (have && d < z.R && head.y < z.A.y + z.H && head.y > z.A.y - 3f) HurtMe(z.Fx);
                    done = now > z.T2;
                }
                if (!done) continue;
                Away(z.Go); Away(z.MarkGo);
                hz.RemoveAt(i);
            }
        }

        // ---- building it ----

        private static void Remove()
        {
            on = false;
            act = -1;
            dying = 0f;
            quiet = Time.time + 3f;                      // late messages must not bring it back
            Away(root); Away(bar);
            root = bar = null;
            barFill = null;
            part.Clear();
            for (int i = 0; i < Segs; i++) { Away(seg[i]); seg[i] = null; segModel[i] = null; }
            foreach (var z in hz) if (z.Type == Tree && z.T2 > Time.time) z.T2 = Time.time;        // his trees go back into the ground
        }

        private static string SegWants(int i) => i == Segs - 1 ? "wyrmtail" : i % 2 == 1 && health[i / 2] > 0 ? "wyrmarm" : "wyrmseg";

        private static bool BuildIt()
        {
            part.Clear();
            root = Build(K.Model, K.Groups, part);
            if (root == null) return false;
            root.transform.position = shown;
            root.transform.localScale = Vector3.one * K.Scale;
            Frost.Capsule(root.transform, new Vector3(K.Body[0], K.Body[1], K.Body[2]), K.Body[3], K.Body[4]);
            bar = Frost.Bar(K.Bar, out barFill);
            for (int i = 0; i < 4; i++) legShown[i] = true;
            trail.Clear();
            return true;
        }

        private static Vector3 SpotAt(int i)
        {
            if (kind == Wyrm)
            {
                var s = seg[i == Core ? Segs - 1 : 1 + 2 * i];
                return s != null ? s.transform.TransformPoint(K.Spot[i]) : Up(shown, -50f);
            }
            return part.TryGetValue(K.SpotGroups[i], out var tr) && tr != null ? tr.TransformPoint(K.Spot[i]) : shown;
        }

        // ---- what the host decides ----

        private static void SendState(bool sure)
        {
            nextSend = Time.time + (act >= 0 ? 0.1f : 0.2f);
            if (Time.time > nextFull) { nextFull = Time.time + 3f; sure = true; }
            heard = Time.time;
            var d = new object[] { "beast", kind, pos, yaw, (int[])health.Clone(), strength, Time.time - born, act, Time.time - actAt, aim, seq, home };
            if (sure) Link.SendOwn(d); else Link.SendFast(d);
        }

        private static void Begin(int a, Vector3 to)
        {
            act = a;
            actAt = Time.time;
            aim = to;
            cues = 0;
            seq++;
            from = pos;
            var way = new Vector3(to.x - pos.x, 0f, to.z - pos.z);
            if (way.magnitude > 1f) flat = way.normalized;
            if (Games.Host) SendState(true);
        }

        /// <summary>Host: it comes. caller = where the one who called it stands.</summary>
        internal static void Summon(int which, Vector3 where, Vector3 caller)
        {
            if (Model(kinds[which].Model) == null) { Plugin.Say("beasts.txt is missing from the mod", true); return; }
            kind = which;
            home = where;
            var away = new Vector3(where.x - caller.x, 0f, where.z - caller.z);
            away = away.magnitude > 2f ? away.normalized : Vector3.forward;
            strength = Frost.Size();
            for (int i = 0; i < 5; i++) { health[i] = Most(i); had[i] = true; }
            helped.Clear();
            raged = false;
            lastAct = target = want = -1;
            on = true;
            born = Time.time;
            orbit = 0f;
            gy = home.y;
            pos = shown = home;
            if (which == Monkey) { pos = home + away * 150f; pos.y = FloorAt(pos, home.y); shown = pos; }
            if (which == Roc || which == Widow) pos = shown = Up(home, which == Roc ? 150f : 70f);
            if (which == Wyrm) pos = shown = Up(home, -7f);
            yaw = facing = YawOf(-away);
            Away(root); Away(bar);
            root = bar = null;
            Begin(Arrive, home);
            nextAttack = born + Length[kind][Arrive] + 1f;
            Link.Announce(K.Arrives);
        }

        internal static void Weaken(int percent)
        {
            if (!Games.Host || !on) return;
            for (int i = 0; i < 5; i++) if (health[i] > 0) health[i] = Mathf.Max(1, health[i] * (100 - Mathf.Clamp(percent, 0, 99)) / 100);
            SendState(true);
            Plugin.Say($"The {K.Name} lost {percent}% of its health");
        }

        internal static void Dismiss()
        {
            if (!Games.Host || !on) return;
            Link.SendOwn("beastgone");
            Remove();
        }

        private static void Die()
        {
            on = false;
            act = -1;
            dying = Time.time;
            quiet = Time.time + 7f;
            Sfx.Play("death", shown, 1f, 60f, K.Pitch);
        }

        private static void Damage(int spot, int amount, int by)
        {
            if (!on || spot < 0 || spot > Core || health[spot] <= 0 || (spot == Core) != (GuardsLeft == 0)) return;
            helped.Add(by);
            health[spot] = Mathf.Max(0, health[spot] - Mathf.Max(1, amount));
            if (spot == Core && !raged && health[Core] > 0 && health[Core] < Most(Core) / 2)
            {
                raged = true;                            // once
                health[Core] = Mathf.Max(health[Core], Most(Core) * 2 / 5);
                health[0] = health[1] = Most(0) * 3 / 5;
                Begin(Roar, pos);
                nextAttack = Time.time + Length[kind][Roar] + 0.5f;
                if (kind == Widow) for (int i = 0; i < 3 && Plugin.Alive().Count < 10; i++) Spawner.Make("Crawler");
                Link.Announce(K.Furious);
                return;
            }
            SendState(true);
            if (health[spot] > 0) return;
            if (spot < Core)
            {
                int left = GuardsLeft;
                Link.Announce(left > 0 ? $"One down! {left} left" : K.Open);
                if (act != Arrive) { Begin(HurtAct, pos); nextAttack = Time.time + Length[kind][HurtAct] + 0.5f; }
                return;
            }
            Link.Announce($"The {K.Name} is beaten!");
            Link.SendOwn("beastdead");
            Die();
            foreach (int a in helped)
                if (a == Me) Progress.WonFrost(K.Stat, K.Name);
                else if (PhotonNetwork.CurrentRoom.GetPlayer(a) != null) Link.SendOwnTo(a, "beastwin", kind);
        }

        private static void WalkTo(Vector3 to, float speed, float dt)
        {
            var way = new Vector3(to.x - pos.x, 0f, to.z - pos.z);
            float d = way.magnitude;
            if (d < 0.5f) return;
            way /= d;
            pos += way * Mathf.Min(speed * dt, d);
            yaw = YawOf(way);
            flat = way;
        }

        private static void Lead(float dt)
        {
            float now = Time.time, t = now - actAt;
            if (now > nextTarget)
            {
                nextTarget = now + 1.5f;
                float near = 1e9f, crowd = Frost.Size();
                target = -1;
                foreach (var kv in Games.Places())
                {
                    var who = PhotonNetwork.CurrentRoom.GetPlayer(kv.Key);
                    if (who == null || !Frost.Sees(who) || Gym.Contains(kv.Value) || Flat(kv.Value, pos) > near) continue;
                    near = Flat(kv.Value, pos);
                    target = kv.Key;
                }
                if (Mathf.Abs(crowd - strength) > 0.01f)         // someone came or left
                {
                    for (int i = 0; i < 5; i++) if (health[i] > 0) health[i] = Mathf.Max(1, Mathf.RoundToInt(health[i] * crowd / strength));
                    strength = crowd;
                }
            }
            Vector3 T = home;
            bool has = false;
            if (target == Me)
            {
                var pm = PlayerManager.instance;
                has = pm != null && pm.centerEyeAnchor != null;
                if (has) T = pm.centerEyeAnchor.transform.position;
            }
            else if (target >= 0 && Games.HeadOf(target, out var seen)) { has = true; T = seen; }
            var O = new Vector3(home.x + Mathf.Cos(orbit) * 42f, home.y + 30f + Mathf.Sin(orbit * 2f) * 4f, home.z + Mathf.Sin(orbit) * 42f);
            float d = Flat(T, pos), speed = raged ? 1.35f : 1f;
            if (now > nextGround) { nextGround = now + 0.2f; gy = FloorAt(pos, kind == Roc || act == Arrive ? home.y : gy); }
            if (act >= 0 && t > Length[kind][act]) { lastAct = act; act = -1; nextAttack = now + (raged ? 1f : 2.2f); from = pos; }
            if (kind == Roc) orbit += (raged ? 0.5f : 0.35f) * dt;
            int a = act, pick = -1;
            float r = UnityEngine.Random.value;
            if (kind == Monkey)
            {
                if (a == Arrive)
                {
                    if (t < 4.4f) { var p = Vector3.Lerp(from, home, Mathf.SmoothStep(0f, 1f, t / 4.4f)); pos = new Vector3(p.x, gy, p.z); yaw = YawOf(home - from); }
                    else { float q = (t - 4.4f) / 0.8f; pos = Up(home, t < 5.2f ? 56f * q * (1f - q) : 0f); }
                }
                else if (a == A3) { float q = Mathf.Clamp01((t - 0.5f) / 1.1f); pos = Up(Vector3.Lerp(from, aim, q), 40f * q * (1f - q)); }
                else if (a < 0)
                {
                    pos.y = gy;
                    if (has && d > 3f) yaw = YawOf(T - pos);
                    if (want == A2)                      // he needs bananas: to the nearest tree first
                    {
                        var tree = NearestTree(pos);
                        if (tree == null) want = -1;
                        else if (Flat(tree.A, pos) > 11f) WalkTo(tree.A, 11f * speed, dt);
                        else { want = -1; pick = A2; }
                    }
                    else if (now < nextAttack || !has) { if (has && d > 22f) WalkTo(T, 9f * speed, dt); }
                    else if (d < 15f && lastAct != A4 && r < 0.6f) pick = A4;
                    else if (d > 26f && r < 0.4f) pick = A3;
                    else if (Trees > 0 && lastAct != A2 && r < 0.75f) want = A2;
                    else pick = Trees < 12 ? A1 : raged ? Roar : A3;
                }
            }
            else if (kind == Roc)
            {
                if (a == Arrive) pos = Up(O, 150f * (1f - Mathf.SmoothStep(0f, 1f, t / 4f)));
                else if (a == HurtAct) pos = Vector3.Lerp(from, new Vector3(from.x, gy + 2f, from.z), Mathf.SmoothStep(0f, 1f, t));
                else if (a == A1)
                {
                    if (t >= 0.6f) pos = t < 1.8f ? Vector3.Lerp(from, aim, Mathf.SmoothStep(0f, 1f, (t - 0.6f) / 1.2f)) : Vector3.Lerp(aim, O, Mathf.SmoothStep(0f, 1f, (t - 1.8f) / 1.6f));
                    if (t > 0.6f && t < 1.8f) yaw = YawOf(aim - from);
                }
                else if (a == A4)
                {
                    var back = new Vector3(from.x - aim.x, 0f, from.z - aim.z);
                    back = back.magnitude > 1f ? back.normalized : Vector3.forward;
                    pos = Vector3.Lerp(from, Up(aim + back * 25f, 9f), Mathf.SmoothStep(0f, 1f, t / 0.8f));
                    yaw = YawOf(-back);
                }
                else
                {
                    pos = Vector3.Lerp(pos, O, 1f - Mathf.Exp(-1.5f * dt));
                    yaw = YawOf(new Vector3(-Mathf.Sin(orbit), 0f, Mathf.Cos(orbit)));
                    if (a < 0 && now > nextAttack && has) pick = r < 0.35f ? A1 : r < 0.6f ? A2 : r < 0.85f ? A3 : A4;
                }
            }
            else if (kind == Wyrm)
            {
                if (a == Arrive || a == A1)
                {
                    if (t < 1.2f) { var p = Vector3.Lerp(from, aim, Mathf.SmoothStep(0f, 1f, t)); pos = new Vector3(p.x, gy - 7f, p.z); }
                    else if (t < 2f) pos = Up(aim, -7f + 29f * Mathf.SmoothStep(0f, 1f, (t - 1.2f) / 0.8f));
                    else { float q = Mathf.Clamp01((t - 2f) / 1.4f); pos = Up(aim + flat * (24f * q), 22f - 29f * q * q); }
                    yaw = YawOf(flat);
                }
                else if (a == A2)
                {
                    pos.y = gy + (t < 0.6f ? -7f + 18f * Mathf.SmoothStep(0f, 1f, t / 0.6f) : t < 2.3f ? 11f : 11f - 18f * Mathf.SmoothStep(0f, 1f, (t - 2.3f) / 0.7f));
                    yaw = YawOf(aim - pos);
                }
                else if (a == A3)
                {
                    float a0 = Mathf.Atan2(from.z - aim.z, from.x - aim.x) + 1.2f * t;
                    var c = new Vector3(aim.x + Mathf.Cos(a0) * 22f, gy - 0.5f, aim.z + Mathf.Sin(a0) * 22f);
                    yaw = YawOf(c - pos);
                    pos = Vector3.Lerp(from, c, Mathf.SmoothStep(0f, 1f, t / 0.6f));
                }
                else if (a == HurtAct) { WalkTo(pos + flat * 10f, 4f, dt); pos.y = Mathf.Lerp(pos.y, gy + 1.5f, 3f * dt); }
                else if (a < 0)
                {
                    pos.y = Mathf.Lerp(pos.y, gy - 7f, 3f * dt);
                    if (has && d > 12f) WalkTo(T, 12f * speed, dt);
                    if (now > nextAttack && has && d < 34f) pick = r < 0.4f ? A1 : r < 0.6f ? A2 : r < 0.85f ? A3 : A4;
                }
            }
            else
            {
                if (a == Arrive) pos = Up(home, 70f * (1f - Mathf.SmoothStep(0f, 1f, t / 3.5f)));
                else if (a == A2) { float q = Mathf.Clamp01(t - 0.4f); pos = Up(Vector3.Lerp(from, aim, q), 36f * q * (1f - q)); }
                else if (a < 0)
                {
                    pos.y = gy;
                    if (has && d > 3f) yaw = YawOf(T - pos);
                    if (now < nextAttack || !has) { if (has && d > 20f) WalkTo(T, 11f * speed, dt); }
                    else if (lastAct == A1 && r < 0.7f) pick = A2;
                    else if (d < 16f && lastAct != A3 && r < 0.6f) pick = A3;
                    else pick = r < 0.4f ? A1 : r < 0.65f && d > 14f ? A2 : r < 0.85f ? A4 : A3;
                }
            }
            if (pick >= 0)
            {
                var to = T;
                if (!(kind == Roc && pick == A1)) to.y = FloorAt(T, T.y - 1.5f);
                Begin(pick, to);
            }
            if (now > nextSend) SendState(false);
        }

        // ---- what everyone sees: how it stands, and what its attacks do ----

        private static void Throw(string model, Vector3 a, Vector3 b, float takes, float r, float arc, float size, string mark, int fx)
        {
            Hazard(Shot, model, a, b, Time.time, Time.time + takes, Time.time + takes, r, arc, Vector3.one * size, mark, fx);
            Sfx.Play("throw", a, 1f, 20f, K.Pitch);
        }

        private static void Place(string model, Vector3 p, float strikes, float lasts, float r, float h, Vector3 scale, string mark)
        {
            p.y = FloorAt(p, p.y);
            Hazard(Zone, model, p, p, Time.time, strikes, strikes + lasts, r, h, scale, mark, 0);
        }

        private static void Push(Vector3 by)
        {
            var pm = PlayerManager.instance;
            if (pm == null || pm.player == null) return;
            var body = pm.player.GetComponent<CharacterController>();
            if (body == null) body = pm.player.GetComponentInParent<CharacterController>();
            if (body != null && body.enabled) body.Move(by);
        }

        private static void Acting(Vector3 head, bool have, float dt)
        {
            float now = Time.time, t = now - actAt;
            Vector3 body = Up(shown, K.Middle);
            int n;
            if (act == Roar && Cue(7, 0f)) Sfx.Play("roar", body, 1f, 80f, K.Pitch);
            if (act == HurtAct && Cue(7, 0f)) Sfx.Play("pain", body, 1f, 60f, K.Pitch);
            if (kind == Monkey)
            {
                if (act == Arrive)
                {
                    if (Cue(0, 0f)) Sfx.Play("roar", body, 1f, 200f, K.Pitch);
                    if (Cue(1, 5.2f))
                    {
                        RingAt(home);
                        Sfx.Play("slam", home, 1f, 60f, 0.7f);
                        for (int i = 0; i < 6; i++) { var p = Around(home, 14f, 34f); p.y = FloorAt(p, home.y); Hazard(Tree, "jtree", p, p, now, now + 0.5f + i * 0.12f, now + 60f, 3.4f, 20f + Rr() * 6f, Vector3.one, "bmark", 0); }
                    }
                }
                else if (act == Roar) { for (int i = 0; i < 3; i++) if (Cue(i, 0.7f + i * 0.5f)) { RingAt(shown); Sfx.Play("slam", shown, 1f, 50f, 0.9f); } }
                else if (act == A1)
                {
                    n = raged ? 9 : 6;
                    if (Cue(0, 0.25f))
                        for (int i = 0; i < n; i++)
                        {
                            var p = i == 0 ? aim : i % 3 == 2 ? Around(shown, 12f, 30f) : Around(aim, 6f, 26f);
                            p.y = FloorAt(p, aim.y);
                            Hazard(Tree, "jtree", p, p, now, actAt + 1.15f + i * 0.1f, now + 55f, 3.4f, 20f + Rr() * 6f, Vector3.one, "bmark", 0);
                        }
                    if (Cue(1, 1.1f)) { RingAt(shown); Sfx.Play("slam", shown, 1f, 60f, 0.7f); Dust(shown, 12f); }
                }
                else if (act == A2)
                {
                    n = raged ? 5 : 3;
                    for (int i = 0; i < n; i++) if (Cue(i, 1f + i * 0.45f)) Throw("banana", SpotAt(0), i == 0 ? aim : Around(aim, 3f, 12f), 1.3f, 5.5f, 9f, 2.6f, "bmark", 0);
                }
                else if (act == A3)
                {
                    if (Cue(0, 0f)) Hazard(Zone, null, aim, aim, now, actAt + 1.6f, actAt + 1.85f, 8f, 8f, Vector3.one, "bmark", 0);
                    if (Cue(1, 1.6f)) RingAt(aim);
                }
                else if (act == A4 && Cue(0, 0.8f))
                {
                    Sfx.Play("throw", body, 1f, 30f, 0.6f);
                    for (int i = 0; i < 8; i++) Dust(shown + Ahead(i * 45f) * 11f, 5f);
                    if (have && Flat(head, shown) < 14f && head.y < shown.y + 5.5f) HurtMe(0);
                }
                if (moved > 3f && shown.y < gy + 1f && now > nextStep) { nextStep = now + 0.32f; Sfx.Play("step", shown, 0.8f, 25f, 0.8f); Dust(shown, 4f); }
            }
            else if (kind == Roc)
            {
                if (act == Arrive && Cue(0, 0f)) Sfx.Play("roar", shown, 1f, 250f, K.Pitch);
                if (act == A1) { if (Cue(0, 0.4f)) Sfx.Play("launch", shown, 1f, 80f, 0.7f); if (have && t > 1f && t < 2.3f && Vector3.Distance(head, shown) < 7f) HurtMe(0); }
                else if (act == A2) { n = raged ? 8 : 5; for (int i = 0; i < n; i++) if (Cue(i, 0.8f + i * 0.2f)) Throw("feather", shown, i == 0 ? aim : Around(aim, 2f, 10f), 0.8f, 3.2f, 1.5f, 4f, "zmark", 0); }
                else if (act == A3)
                {
                    n = raged ? 9 : 6;
                    if (Cue(0, 0.3f)) { Sfx.Play("charge", shown, 1f, 120f, 1f); for (int i = 0; i < n; i++) Place("bolt", i == 0 ? aim : Around(aim, 5f, 23f), actAt + 1.6f + i * 0.22f, 0.45f, 4.5f, 90f, new Vector3(2.2f, 1f, 2.2f), "zmark"); }
                }
                else if (act == A4 && t > 0.8f && t < 2.2f)
                {
                    Vector3 f = Ahead(facing), to = head - shown;
                    to.y = 0f;
                    if (have && to.magnitude < 45f && to.magnitude > 0.1f && Vector3.Dot(to.normalized, f) > 0.5f && !Gym.Inside) Push(f * (14f * dt));
                    if (now > nextDust) { nextDust = now + 0.1f; AddBit("bfluff", shown + UnityEngine.Random.insideUnitSphere, Up(f, -0.2f) * 40f, 1f, 1.5f, 2f, false); }
                }
            }
            else if (kind == Wyrm)
            {
                bool under = shown.y < gy - 2f;
                if (under && moved > 2f && now > nextDust) { nextDust = now + 0.22f; Dust(new Vector3(shown.x, gy + 0.3f, shown.z), 5f); }
                if (have && !under && Vector3.Distance(head, shown) < 4.8f) HurtMe(0);
                if (act == Arrive || act == A1)
                {
                    if (Cue(0, 0f)) { Hazard(Zone, null, aim, aim, now, actAt + 1.2f, actAt + 1.7f, 5.5f, 26f, Vector3.one, "bmark", 0); Sfx.Play("rumble", aim, 1f, 60f, 1f); }
                    if (Cue(1, 1.2f)) { Sfx.Play("blast", aim, 1f, 60f, 0.7f); Burst("brock", aim, 6, 12f, 0.5f); }
                }
                else if (act == A2) { n = raged ? 5 : 3; for (int i = 0; i < n; i++) if (Cue(i, 1.1f + i * 0.3f)) Throw("brock", Up(shown, 2f), i == 0 ? aim : Around(aim, 3f, 12f), 1.2f, 5f, 8f, 2.2f, "bmark", 0); }
                else if (act == A4 && Cue(0, 0f)) { Hazard(Zone, null, aim, aim, now, actAt + 1.8f, actAt + 2.4f, 10f, 3.2f, Vector3.one, "bmark", 0); Sfx.Play("rumble", aim, 1f, 60f, 1.2f); }
            }
            else
            {
                if (act == Arrive && Cue(0, 3.5f)) { Sfx.Play("slam", home, 1f, 60f, 1f); Dust(home, 10f); Sfx.Play("growl", body, 1f, 80f, K.Pitch); }
                if (act == A1) { n = raged ? 5 : 3; for (int i = 0; i < n; i++) if (Cue(i, 0.8f + i * 0.4f)) Throw("bweb", body + Ahead(facing) * 5f, i == 0 ? aim : Around(aim, 3f, 11f), 1f, 4.5f, 4f, 2.5f, "gmark", 1); }
                else if (act == A2)
                {
                    if (Cue(0, 0f)) Hazard(Zone, null, aim, aim, now, actAt + 1.4f, actAt + 1.65f, 7f, 7f, Vector3.one, "bmark", 0);
                    if (Cue(1, 1.4f)) Dust(aim, 10f);
                }
                else if (act == A3) { n = raged ? 7 : 5; if (Cue(0, 0.3f)) for (int i = 0; i < n; i++) Place("bstab", i == 0 ? aim : Around(aim, 2f, 10f), actAt + 1f + i * 0.2f, 0.5f, 3f, 8f, new Vector3(4.5f, 2.6f, 4.5f), "bmark"); }
                else if (act == A4)
                {
                    n = raged ? 7 : 5;
                    if (Cue(0, 0.6f)) { Sfx.Play("breath", body, 1f, 40f, 1.5f); for (int i = 0; i < n; i++) Place("bpool", Around(i % 2 == 1 ? aim : shown, 4f, 16f), actAt + 1.5f + i * 0.12f, 9f, 5.5f, 2.5f, new Vector3(5.5f, 3f, 5.5f), "gmark"); }
                }
                if (moved > 3f && now > nextStep) { nextStep = now + 0.18f; Sfx.Play("step", shown, 0.5f, 20f, 1.8f); }
            }
        }

        private static void Pose(float dt)
        {
            float t = act >= 0 ? Time.time - actAt : 0f, w = Time.time * 6.283f, pitch = 0f, roll = 0f, lift = 0f;
            stride += moved * dt * (kind == Widow ? 1.1f : 0.35f);
            float s = Mathf.Sin(stride), walking = Mathf.Clamp01(moved / 4f);
            if (kind == Monkey)
            {
                float al = s * 30f * walking, ar = -s * 30f * walking;
                bool air = shown.y > gy + 2f;
                if (act == A1)
                {
                    float up = t < 1.1f ? Mathf.SmoothStep(0f, 1f, t / 0.9f) : 0f, down = Mathf.Clamp01((t - 1.1f) / 0.12f);
                    al = ar = -150f * up + 25f * down;
                    pitch = -22f * up + (t < 1.6f ? 12f * down : 0f);
                }
                else if (act == A2)
                {
                    float thrown = Mathf.Repeat(Mathf.Max(t - 0.55f, 0f), 0.45f) / 0.45f;
                    ar = t < 0.55f ? -170f * Mathf.SmoothStep(0f, 1f, t / 0.55f) : -170f + (thrown < 0.6f ? 140f * Mathf.SmoothStep(0f, 1f, thrown * 2.2f) : 0f);
                    pitch = -8f;
                }
                else if (act == Roar) { al = -75f + 28f * Mathf.Sin(w * 5f); ar = -75f - 28f * Mathf.Sin(w * 5f); pitch = -14f; }
                if (air) { al = ar = -120f; pitch = -18f; }
                Turn('l', al, 0f, act == Roar ? 25f : 0f); Turn('r', ar, 0f, act == Roar ? -25f : 0f);
                Turn('1', air ? -50f : -s * 24f * walking, 0f, 0f); Turn('2', air ? -50f : s * 24f * walking, 0f, 0f);
                Turn('t', 0f, Mathf.Sin(w * 0.5f) * 18f, 0f); Turn('h', act == Roar ? -20f : Mathf.Sin(w * 0.25f) * 4f, 0f, 0f);
                lift = Mathf.Abs(s) * 0.25f * walking;
                if (act == A4 && t > 0.4f && t < 1.4f) facing += 720f * dt;
                if (act == HurtAct) { pitch = 14f * Mathf.Sin(t * 9f) * (1f - t / 2f); roll = 10f * Mathf.Sin(t * 7f); }
            }
            else if (kind == Roc)
            {
                bool dive = act == A1 && t > 0.6f && t < 1.8f;
                float flap = dive ? -12f : act == HurtAct ? 10f + 6f * Mathf.Sin(w * 2f) : Mathf.Sin(w * (act == A4 ? 2.2f : 0.9f)) * (act == A4 ? 42f : 30f);
                Turn('r', 0f, dive ? 35f : 0f, flap); Turn('l', 0f, dive ? -35f : 0f, -flap);
                Turn('t', Mathf.Sin(w * 0.9f) * 8f, 0f, 0f); Turn('h', act == A2 || act == A3 ? 25f : 0f, 0f, 0f);
                pitch = act == A1 ? (dive ? 35f : t >= 1.8f ? -25f : 0f) : act == A4 ? -30f : 0f;
                roll = act < 0 || act == A2 || act == A3 ? -14f : 0f;
            }
            else if (kind == Widow)
            {
                const string legs = "1234uvfg";
                for (int i = 0; i < 8; i++)
                {
                    float ph = (i % 2 == i / 2 % 2 ? s : -s) * walking, side = i % 2 == 1 ? -1f : 1f, y = ph * 16f * side, z = side * Mathf.Max(ph, 0f) * 14f;
                    if (act == A3 && i < 2)
                    {
                        float up = t < 1f ? Mathf.SmoothStep(0f, 1f, t / 0.8f) : 0f, down = t < 2.2f ? Mathf.Clamp01((t - 1f) / 0.1f) : 0f;
                        z = side * (55f * up - 20f * down);
                    }
                    if (act == A2 && shown.y > gy + 1.5f) z = side * -28f;
                    if (act == HurtAct) z = side * 8f * Mathf.Sin(t * 12f + i);
                    Turn(legs[i], 0f, y, z);
                }
                lift = act == A3 ? (t < 1f ? 0.6f * Mathf.SmoothStep(0f, 1f, t / 0.8f) : 0f) : Mathf.Sin(w * 0.6f) * 0.12f;
                pitch = act == A1 || act == A4 ? -16f * Mathf.Clamp01(t / 0.5f) : act == A3 ? -10f : 0f;
            }
            if (dying > 0f)
            {
                float k = Mathf.Clamp01((Time.time - dying) / 3.5f);
                if (kind != Wyrm) roll += 80f * k;
                lift -= K.Wide * 1.2f * k * k;
                pitch += 20f * k;
            }
            if (root == null) return;
            if (kind == Wyrm)
            {
                Vector3 way = trail.Count > 1 ? trail[0] - trail[1] : Ahead(facing);
                root.transform.SetPositionAndRotation(shown, way.sqrMagnitude > 0.0025f ? Look(way) : Quaternion.Euler(0f, facing, 0f));
                for (int i = 0; i < Segs; i++)           // each part of its body follows the way its head went
                {
                    string model = SegWants(i);
                    if (seg[i] == null || segModel[i] != model)
                    {
                        if (seg[i] != null && segModel[i] == "wyrmarm") Burst("brock", seg[i].transform.position, 6, 9f, 0.5f);
                        Away(seg[i]);
                        seg[i] = Thing(model);
                        segModel[i] = model;
                        if (seg[i] != null) { seg[i].transform.localScale = Vector3.one * K.Scale; Frost.Capsule(seg[i].transform, Vector3.zero, 1f, 2.2f); }
                    }
                    if (seg[i] == null) continue;
                    float wantD = (i + 1) * 4f, d = 0f;
                    Vector3 p = shown, q = shown;
                    for (int j = 0; j + 1 < trail.Count; j++)
                    {
                        float step = Vector3.Distance(trail[j], trail[j + 1]);
                        if (d + step >= wantD) { p = Vector3.Lerp(trail[j], trail[j + 1], (wantD - d) / Mathf.Max(0.001f, step)); q = trail[j]; break; }
                        d += step;
                        p = trail[j + 1];
                        q = trail[j];
                    }
                    seg[i].transform.SetPositionAndRotation(Up(p, dying > 0f ? lift : 0f), (q - p).sqrMagnitude > 0.0025f ? Look(q - p) : Quaternion.Euler(0f, facing, 0f));
                }
                return;
            }
            root.transform.SetPositionAndRotation(Up(shown, lift * K.Scale), Quaternion.Euler(pitch, facing, roll));
        }

        // ---- hurting it ----

        private static void Hurt(int spot, int amount)
        {
            var p = SpotAt(spot);
            Burst("bspark", p, 4, 6f, 0.8f);
            Plugin.Show((spot == Core ? "Weak spot hit! " : K.Hit + " ") + amount);
            Sfx.Play("tink", p, 1f, 6f, UnityEngine.Random.Range(0.9f, 1.15f));
            if (Games.Host) Damage(spot, amount, Me); else Link.SendOwn("beasthit", spot, amount);
        }

        private static int SpotNear(Vector3 p, float reach)
        {
            if (!Alive) return -1;
            int best = -1;
            bool open = GuardsLeft == 0;
            for (int i = 0; i <= Core; i++)
            {
                if (health[i] <= 0 || (i == Core) != open) continue;
                float d = Vector3.Distance(p, SpotAt(i)) - K.Reach[i];
                if (d < reach) { reach = d; best = i; }
            }
            return best;
        }

        /// <summary>My boomerang or thunder spear came by here.</summary>
        internal static void Thrown(Vector3 p, float reach, int amount)
        {
            if (!Alive || Time.time < nextThrown) return;
            int spot = SpotNear(p, reach);
            if (spot < 0) return;
            nextThrown = Time.time + 0.4f;
            Hurt(spot, amount);
        }

        /// <summary>Part of the boss, so thunder spears explode on it.</summary>
        internal static bool Is(Collider c)
        {
            if (c == null) return false;
            if (root != null && c.transform.IsChildOf(root.transform)) return true;
            foreach (var s in seg) if (s != null && c.transform.IsChildOf(s.transform)) return true;
            return false;
        }

        private static void Cut(PlayerManager pm)
        {
            for (int h = 0; h < 2; h++)
            {
                float force = h == 0 ? StaticVariables.leftForce : StaticVariables.rightForce;
                var blade = h == 0 ? pm.leftBlade : pm.rightBlade;
                if (force < 150f || Time.time < nextCut[h] || blade == null || !blade.activeInHierarchy || StaticVariables.killed) continue;
                var r = blade.GetComponentInChildren<Renderer>();
                int spot = SpotNear(r != null ? r.bounds.center : blade.transform.position, 0.7f);
                if (spot < 0) continue;
                nextCut[h] = Time.time + 0.5f;
                Hurt(spot, Mathf.RoundToInt(Mathf.Min(force, 1000000f)));
            }
        }

        // ---- every frame ----

        internal static void Tick()
        {
            if (models == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            var pm = PlayerManager.instance;
            bool have = pm != null && pm.centerEyeAnchor != null;
            Vector3 head = have ? pm.centerEyeAnchor.transform.position : Vector3.zero;
            BitsTick(dt);
            HazardsTick(head, have);
            if (!PhotonNetwork.InRoom) { if (on || root != null) Remove(); return; }
            if (dying > 0f)
            {
                if (Time.time - dying > 4f) { Remove(); return; }
                Pose(dt);
                if (bar != null) bar.transform.localScale = Vector3.one * 0.001f;
                return;
            }
            if (!on) return;
            if (Games.Host) Lead(dt); else if (Time.time - heard > 12f) { Remove(); return; }
            if (root == null && !BuildIt()) return;
            Vector3 before = shown;
            shown = Vector3.Distance(shown, pos) > 60f ? pos : Vector3.Lerp(shown, pos, 1f - Mathf.Exp(-10f * dt));
            facing += Mathf.DeltaAngle(facing, yaw) * (1f - Mathf.Exp(-8f * dt));
            moved = Mathf.Lerp(moved, Vector3.Distance(shown, before) / Mathf.Max(dt, 0.001f), 6f * dt);
            if (!Games.Host && Time.time > nextGround) { nextGround = Time.time + 0.3f; gy = FloorAt(shown, kind == Roc || kind == Wyrm ? home.y : shown.y); }
            if (kind == Wyrm && (trail.Count == 0 || Vector3.Distance(trail[0], shown) > 0.6f)) { trail.Insert(0, shown); if (trail.Count > 160) trail.RemoveAt(trail.Count - 1); }
            for (int i = 0; i < Core; i++)               // something was cut off
            {
                bool still = health[i] > 0;
                if (had[i] && !still) { Sfx.Play("break", SpotAt(i), 1f, 20f, K.Pitch); Burst(kind == Roc ? "bfluff" : kind == Wyrm ? "brock" : "bspark", SpotAt(i), 8, 9f, 1f); }
                had[i] = still;
                if (kind == Widow && still != legShown[i]) { legShown[i] = still; if (part.TryGetValue(K.SpotGroups[i], out var leg) && leg != null) leg.gameObject.SetActive(still); }
            }
            Pose(dt);
            Acting(head, have, dt);
            float all = 0f, left = 0f;
            for (int i = 0; i < 5; i++) { left += health[i]; all += Most(i); }
            if (bar != null && have)
            {
                Vector3 top = Up(shown, K.Top);
                if (kind == Wyrm) top.y = Mathf.Max(top.y, gy + 6f);
                bar.transform.SetPositionAndRotation(top, Look(top - head));
                if (barFill != null) barFill.localScale = new Vector3(Mathf.Clamp(left / Mathf.Max(all, 1f), 0.001f, 1f), 1f, 1f);
            }
            if (have) Cut(pm);
        }

        // ---- messages ----

        /// <summary>True if the message was one of these.</summary>
        internal static bool Message(PunPlayer from, string what, object[] d)
        {
            if (!what.StartsWith("beast", StringComparison.Ordinal)) return false;
            if (what == "beast")
            {
                if (!from.IsMasterClient || Games.Host || Time.time < quiet || d.Length < 12 || !(d[1] is int k) || !(d[2] is Vector3 p) || !(d[3] is float y) || !(d[4] is int[] hp) || !(d[5] is float s)
                    || !(d[6] is float age) || !(d[7] is int a) || !(d[8] is float actAge) || !(d[9] is Vector3 to) || !(d[10] is int q) || !(d[11] is Vector3 hm)) return true;
                if (k < 0 || k >= kinds.Length || hp.Length != 5 || !Ok(p) || !Ok(to) || !Ok(hm) || !Ok(y) || !Ok(s) || !Ok(age) || !Ok(actAge) || a < -1 || a >= Acts) return true;
                bool first = !on || k != kind;
                if (first)
                {
                    Away(root); Away(bar);
                    root = bar = null;
                    for (int i = 0; i < Segs; i++) { Away(seg[i]); seg[i] = null; }
                    kind = k; shown = p; facing = y % 360f; gy = hm.y; born = Time.time - age; seq = q - 1; dying = 0f;
                    trail.Clear();
                }
                on = true;
                heard = Time.time;
                home = hm;
                pos = p;
                yaw = y % 360f;
                strength = Mathf.Clamp(s, 0.5f, 20f);
                Array.Copy(hp, health, 5);
                if (first) for (int i = 0; i < 5; i++) had[i] = health[i] > 0;
                if (q != seq)
                {
                    seq = q;
                    act = a;
                    actAt = Time.time - Mathf.Clamp(actAge, 0f, 30f);
                    aim = to;
                    cues = first && actAge > 1f ? ~0 : 0;        // I came later: what is already over is not shown again
                }
                else if (a < 0) act = -1;
                return true;
            }
            if (what == "beasthit") { if (Games.Host && d.Length > 2 && d[1] is int spot && d[2] is int amount && Link.Ready(from, "beasthit", 0.1f)) Damage(spot, amount, from.ActorNumber); }
            else if (what == "beastdead") { if (from.IsMasterClient && on) Die(); }
            else if (what == "beastgone") { if (from.IsMasterClient) Remove(); }
            else if (what == "beastwin") { if (from.IsMasterClient && d.Length > 1 && d[1] is int won && won >= 0 && won < kinds.Length && Link.Ready(from, "beastwin", 60f)) Progress.WonFrost(kinds[won].Stat, kinds[won].Name); }
            return true;
        }
    }
}
