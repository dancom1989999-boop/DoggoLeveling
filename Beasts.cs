// Eight bosses built from simple shapes: the Monkey King, the Storm Roc, the Sand Wyrm, the Widow Queen, the Kraken, the Ember Dragon, the Stone Golem
// and the Ghost Samurai. What they look like is in art/beasts.txt.
// The host moves the boss, picks its attacks and counts its health. Everyone with DoggoLeveling sees it, and every player's own game
// says whether that player was hit. Each has four weak spots that have to be cut first, and then one more that ends the fight.
// Also in here: the dangers on the ground and in the air that they, and the monsters of the dungeon, make.
using System;
using System.Collections.Generic;
using System.Globalization;
using AoQShared;
using Photon.Pun;
using UnityEngine;
using Object = UnityEngine.Object;
using PunPlayer = Photon.Realtime.Player;

namespace DoggoLeveling
{
    internal static partial class Beasts
    {
        internal const int Monkey = 0, Roc = 1, Wyrm = 2, Widow = 3, Kraken = 4, Dragon = 5, Golem = 6, Samurai = 7, Ripper = 8, Jack = 9;
        private const int Arrive = 0, HurtAct = 1, Roar = 2, A1 = 3, A2 = 4, A3 = 5, A4 = 6, A5 = 7, A6 = 8, Acts = 23, Core = 4, Segs = 12;
        internal const int Tree = 1, Shot = 2, Ring = 3, Zone = 4;
        // Monkey King: slam, bananas, leap, spin, swinging through his trees.  Storm Roc: dive, feathers, lightning, gust.
        // Sand Wyrm: erupt, spit, circle, sinkhole.  Widow Queen: webs, pounce, stabs, poison.
        // The Kraken, the Ember Dragon, the Stone Golem and the Ghost Samurai have their own moves and their own way to be beaten: see Beasts2.cs.
        // The last one uses what stands on the map: he tears out a house or a tree and throws it, it perches on the highest roof,
        // it comes up through a house, she jumps on a roof and shoots from there.
        private static readonly float[][] Length =
        {
            new[] { 6.2f, 2f, 2.6f, 2.6f, 3.2f, 2.4f, 1.9f, 6.6f, 3.6f }, new[] { 4f, 6f, 2f, 3.4f, 2.6f, 3.6f, 2.6f, 0f, 6f },
            new[] { 3.8f, 5f, 2f, 3.8f, 3f, 4.2f, 3f, 0f, 4.2f }, new[] { 4.5f, 2.2f, 2f, 2.4f, 2.4f, 2.6f, 3f, 0f, 5.4f },
            new[] { 4f, 2.2f, 2f, 2.8f, 3.2f, 2.8f, 2.4f, 4.4f, 3.6f }, new[] { 4f, 9f, 2f, 3.4f, 3.4f, 4.4f, 2.8f, 0f, 6f },
            new[] { 4f, 3f, 2.6f, 2.8f, 3.6f, 3f, 2.4f, 6f, 17f }, new[] { 3f, 6f, 2.4f, 2.6f, 2.4f, 2.8f, 3f, 8f, 0f },
            new[] { 17.5f, 3f, 5f, 3.6f, 4.2f, 3.9f, 7.5f, 4.4f, 6f },
            // the lumberjack: arrive, -, roar, throw, spear, spin, split, logs, chop | rage, rush, kick, frenzy, spray, drop | wobble, felled, burn | inferno, cross, waves, rain, crushed
            new[] { 15.5f, 3f, 2.8f, 6.6f, 5.2f, 4.4f, 3.2f, 4.4f, 5.4f, 9.6f, 4.4f, 4.6f, 5.3f, 4.1f, 4f, 9f, 8.8f, 8.6f, 7f, 7.2f, 4.6f, 4.4f, 4.6f }
        };
        private static readonly int[] GuardSeg = { 2, 5, 7, 9 };          // which parts of the wyrm's body carry a glowing ring

        // art/beasthits.txt: which part hangs on which, where blades and hooks can touch each part, and where the weak spots are.
        private struct HitShape { internal char G; internal Vector3 A, B; internal float R; }
        private struct Weak { internal char G; internal Vector3 At; internal float Reach; }
        private static readonly Dictionary<string, string> parents = new Dictionary<string, string>();
        private static readonly Dictionary<string, List<HitShape>> hits = new Dictionary<string, List<HitShape>>();
        private static readonly Dictionary<string, Weak[]> spots = new Dictionary<string, Weak[]>();
        private static readonly Weak[] WyrmSpots =
        {
            new Weak { G = 'b', Reach = 3.6f }, new Weak { G = 'b', Reach = 3.6f }, new Weak { G = 'b', Reach = 3.6f }, new Weak { G = 'b', Reach = 3.6f },
            new Weak { G = 'b', At = new Vector3(0f, 0f, -2.5f), Reach = 3f }
        };

        private sealed class Kind
        {
            internal string Name, Stat, Arrives, Guards, Hit, Open, Furious, Got, Model, Bar, Groups;
            internal float Scale, Top, Pitch, Wide, Middle;
            internal int Like = -1;              // it moves like this one, -1 = like itself
        }

        private static readonly Kind[] kinds =
        {
            new Kind
            {
                Name = "Monkey King", Stat = "monkey", Arrives = "The Monkey King is coming! Cut the golden rings on his wrists and ankles", Guards = "golden rings left: wrists and ankles", Hit = "Ring hit!",
                Open = "His crown is open! Cut the red jewel on top of his head", Furious = "The Monkey King is furious! Two rings grew back", Got = "The Monkey King got you",
                Model = "monkey", Bar = "FFC83D", Scale = 7f, Top = 21f, Pitch = 0.8f, Wide = 7f, Middle = 9f, Groups = "bhtlr12uv345678"
            },
            new Kind
            {
                Name = "Storm Roc", Stat = "roc", Arrives = "The Storm Roc is here! Cut the bright feathers on its wings, its tail and its crest", Guards = "bunches of feathers left: both wings, the tail and the crest", Hit = "Feathers hit!",
                Open = "The storm stone on its back is open! Cut it", Furious = "The Storm Roc is furious! Its wings healed", Got = "The Storm Roc got you",
                Model = "roc", Bar = "6FD8FF", Scale = 6.5f, Top = 11f, Pitch = 1.9f, Wide = 8f, Middle = 0f, Groups = "bhtlr12uv5678"
            },
            new Kind
            {
                Name = "Sand Wyrm", Stat = "wyrm", Arrives = "The Sand Wyrm is coming! Cut its four glowing rings when it comes out of the ground", Guards = "glowing rings left on its body", Hit = "Ring hit!",
                Open = "Its tail is open! Cut the purple stone at the end of it", Furious = "The Sand Wyrm is furious! Two rings grew back", Got = "The Sand Wyrm got you",
                Model = "wyrmhead", Bar = "E0A84A", Scale = 3.2f, Top = 10f, Pitch = 0.6f, Wide = 4.6f, Middle = 0f, Groups = "blr12"
            },
            new Kind
            {
                Name = "Widow Queen", Stat = "widow", Arrives = "The Widow Queen is coming down! Cut her four legs with the red bands", Guards = "legs with red bands left", Hit = "Leg hit!",
                Open = "The red mark on her back is open! Cut it", Furious = "The Widow Queen is furious! Two legs grew back, and she calls her brood", Got = "The Widow Queen got you",
                Model = "spider", Bar = "E5383B", Scale = 5.5f, Top = 15f, Pitch = 1.4f, Wide = 7f, Middle = 5.5f, Groups = "bthlr1234uvfgABCDEFGN"
            },
            new Kind
            {
                Name = "Kraken", Stat = "kraken", Arrives = "The Kraken comes out of the ground! Nothing cuts it. Hit its powder barrels back at it", Guards = "", Hit = "Barrel hit!",
                Open = "", Furious = "The Kraken is furious! It spits more barrels, and they burn faster", Got = "The Kraken got you",
                Model = "kraken", Bar = "E5383B", Scale = 7f, Top = 24f, Pitch = 0.6f, Wide = 8f, Middle = 8f, Groups = "b1234uvfgABCDEFGN"
            },
            new Kind
            {
                Name = "Ember Dragon", Stat = "ember", Arrives = "The Ember Dragon is here! While it burns nothing cuts it. Hide behind a pillar of ice when it dives at you", Guards = "", Hit = "Stone hit!",
                Open = "", Furious = "The Ember Dragon is furious! It flies faster", Got = "The Ember Dragon got you",
                Model = "wyvern", Bar = "FF8A3D", Scale = 6f, Top = 14f, Pitch = 0.9f, Wide = 8f, Middle = 7f, Groups = "bhtlr125678", Like = Roc
            },
            new Kind
            {
                Name = "Stone Golem", Stat = "golem", Arrives = "The Stone Golem wakes up! Watch how its runes light up, and cut them in the same order", Guards = "", Hit = "Rune",
                Open = "", Furious = "Only one more time! The Stone Golem gets faster", Got = "The Stone Golem got you",
                Model = "golem", Bar = "6FD8FF", Scale = 7f, Top = 21f, Pitch = 0.5f, Wide = 7f, Middle = 9f, Groups = "bhtlr12uv345678", Like = Monkey
            },
            new Kind
            {
                Name = "Ghost Samurai", Stat = "samurai", Arrives = "The Ghost Samurai is here! Blades go through him. Swing hard just when he strikes at you", Guards = "", Hit = "Cut!",
                Open = "", Furious = "The Ghost Samurai is furious! Now there are four of him. Only the real one has a shadow", Got = "The Ghost Samurai got you",
                Model = "samurai", Bar = "8FE3FF", Scale = 6f, Top = 19f, Pitch = 1.3f, Wide = 5f, Middle = 8f, Groups = "bhtlr12uv345678", Like = Monkey
            },
            new Kind
            {
                Name = "Wall Ripper", Stat = "ripper", Arrives = "Something huge is behind the back wall of Shiganshina! Get away from the wall", Guards = "", Hit = "Wound hit!",
                Open = "", Furious = "The Wall Ripper is furious!", Got = "The Wall Ripper got you",
                Model = "ripper", Bar = "E5383B", Scale = 26f, Top = 86f, Pitch = 0.35f, Wide = 22f, Middle = 40f, Groups = "bhtlr12uv345678", Like = Monkey
            },
            new Kind
            {
                Name = "Giant Lumberjack", Stat = "jack", Arrives = "Something snores in the giant house, far out in the forest.. The Giant Lumberjack is waking up!", Guards = "", Hit = "Notch hit!",
                Open = "", Furious = "The Giant Lumberjack is furious!", Got = "The Giant Lumberjack got you",
                Model = "jack", Bar = "E5383B", Scale = 10f, Top = 28f, Pitch = 0.8f, Wide = 5f, Middle = 13f, Groups = "bhlr12uv3456xsABC", Like = Monkey
            }
        };

        private static Dictionary<string, Pet> models;
        private static int kind;
        internal static int Now => kind;
        private static Kind K => kinds[kind];
        private static int Like => kinds[kind].Like >= 0 ? kinds[kind].Like : kind;
        private static bool Legs => kind == Widow;                           // its weak spots are whole legs
        private static bool Own => kind >= Kraken;                           // its own way to be beaten: see Beasts2.cs
        private static Weak[] Spots => kind != Wyrm && spots.TryGetValue(K.Model, out var found) ? found : WyrmSpots;

        // What the host decides, and everyone hears.
        private static bool on, raged;
        private static readonly int[] health = new int[5];
        private static readonly bool[] had = new bool[5], legShown = new bool[4];
        private static readonly HashSet<int> helped = new HashSet<int>();
        private static readonly float[] Widths = { 5f, 6f, 4f, 5f, 7f, 6f, 6f, 2.2f, 0f, 0f };      // how wide each boss is for trees and houses
        private static float nextCrash;
        private static int act = -1, cues, seq, lastAct = -1, target = -1, want = -1;
        private static Vector3 pos, shown, aim, home, from, flat = Vector3.forward;
        private static readonly Vector3[] sw = new Vector3[3];        // the three trees he swings through
        private static bool groveMade;
        private static Ruins.Ruin prey;                  // host: the house or tree it is going to use
        private static GameObject load;                  // what he holds over his head
        private static float nextWreck, wantUntil;
        private static float yaw, facing, strength = 1f, orbit, stride, gy, moved;
        private static float born, actAt, heard, nextSend, nextFull, nextAttack, nextTarget, dying, quiet, safeUntil, slowUntil, nextThrown, nextDust, nextGround, nextStep;
        private static readonly float[] nextCut = new float[2];
        private static float nextExtra;
        private static uint rs;

        // What I see.
        private static GameObject root, bar, thread;
        private static Transform barFill;
        private static readonly Dictionary<char, Transform> part = new Dictionary<char, Transform>();
        private static readonly GameObject[] seg = new GameObject[Segs];
        private static readonly string[] segModel = new string[Segs];
        private static readonly List<Vector3> trail = new List<Vector3>();

        internal static bool Here => on;
        internal static Vector3 At => shown;
        internal static string Name(int which) => kinds[which].Name;
        internal static string Stat(int which) => kinds[which].Stat;
        internal static int Count => kinds.Length;
        /// <summary>Stuck in a web: my running speed.</summary>
        internal static float Slow => Time.time < slowUntil ? 0.4f : 1f;
        private static int Most(int i) => Own ? i < Core ? 1 : kind == Golem ? 3 : Mathf.RoundToInt((kind == Ripper ? 30000f : kind == Jack ? 18000f : 9000f) * strength) : Mathf.RoundToInt((i == Core ? 9000 : 1500) * strength);
        private static int GuardsLeft { get { int n = 0; for (int i = 0; i < Core; i++) if (health[i] > 0) n++; return n; } }
        private static bool Alive => on && root != null;
        private static int Me => PhotonNetwork.InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : 1;

        internal static void Init()
        {
            JackInit();
            models = new Dictionary<string, Pet>();
            foreach (var p in Pets.Read(Pics.Lines("beasts.txt"))) models[p.Id] = p;
            parents.Clear(); hits.Clear(); spots.Clear();
            foreach (var raw in Pics.Lines("beasthits.txt"))
            {
                var a = raw.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (a.Length < 2 || a[0][0] == '#') continue;
                if (a[0] == "parent") parents[a[1]] = a.Length > 2 ? a[2] : "";
                else if (a[0] == "hit" && a.Length > 9)
                {
                    if (!hits.TryGetValue(a[1], out var shapes)) hits[a[1]] = shapes = new List<HitShape>();
                    shapes.Add(new HitShape { G = a[2][0], A = new Vector3(F(a[3]), F(a[4]), F(a[5])), B = new Vector3(F(a[6]), F(a[7]), F(a[8])), R = F(a[9]) });
                }
                else if (a[0] == "spot" && a.Length > 7)
                {
                    if (!spots.TryGetValue(a[1], out var weak)) spots[a[1]] = weak = new Weak[5];
                    int which = int.Parse(a[2], CultureInfo.InvariantCulture);
                    if (which >= 0 && which < 5) weak[which] = new Weak { G = a[3][0], At = new Vector3(F(a[4]), F(a[5]), F(a[6])), Reach = F(a[7]) };
                }
            }
        }

        private static float F(string text) => float.Parse(text, CultureInfo.InvariantCulture);
        private static Vector3 PivotOf(Pet pet, char g) => pet.Pivots.TryGetValue(g, out var pivot) ? pivot : Vector3.zero;

        internal static Pet Model(string id) => models != null && id != null && models.TryGetValue(id, out var p) ? p : null;

        /// <summary>One object with the whole shape of a model in it.</summary>
        internal static GameObject Thing(string id)
        {
            var p = Model(id);
            return p != null ? Frost.Thing(p) : null;
        }

        /// <summary>A model with parts that can turn: one object for each of these groups, under one root. Parts can hang on other parts (a forearm on an upper arm).</summary>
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
                var look = o.AddComponent<MeshRenderer>();
                look.sharedMaterial = mat;
                Detail.Dress(look);
                parts[g] = o.transform;
            }
            if (parents.TryGetValue(id, out var pairs))
                for (int i = 0; i + 1 < pairs.Length; i += 2)
                {
                    if (!parts.TryGetValue(pairs[i], out var child) || !parts.TryGetValue(pairs[i + 1], out var holder)) continue;
                    child.SetParent(holder, false);
                    child.localPosition = PivotOf(pet, pairs[i]) - PivotOf(pet, pairs[i + 1]);
                }
            if (hits.TryGetValue(id, out var touch))             // something for hooks, spears and blades to touch, on every part
                foreach (var h in touch) if (parts.TryGetValue(h.G, out var owner)) Frost.Capsule(owner, h.A, h.B, h.R);
            return go;
        }

        internal static void Clear()                     // a new level: the objects are gone
        {
            on = false;
            act = -1;
            dying = 0f;
            root = bar = thread = load = null;
            prey = null;
            barFill = null;
            groveMade = false;
            part.Clear(); trail.Clear(); helped.Clear(); bits.Clear(); hz.Clear();
            OwnGone();
            for (int i = 0; i < Segs; i++) { seg[i] = null; segModel[i] = null; }
        }

        internal static string Status()
        {
            if (Own) return OwnStatus();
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
        private static float Sm(float x) => Mathf.SmoothStep(0f, 1f, x);

        // ---- dust, leaves and sparks ----

        private sealed class Bit { internal GameObject Go; internal Vector3 At, Way; internal float Born, Ends, Size, Grow; internal bool Falls; }
        private static readonly List<Bit> bits = new List<Bit>();

        internal static void AddBit(string model, Vector3 where, Vector3 way, float time, float size, float grow, bool falls)
        {
            if (Air.Instead(model, where, way, time, size, grow)) return;
            if (bits.Count >= Detail.MostBits) return;
            var g = Thing(model);
            if (g == null) return;
            g.transform.SetPositionAndRotation(where, model == "healring" || model == "spellmark" ? Quaternion.identity : UnityEngine.Random.rotation);
            g.transform.localScale = Vector3.one * size;
            bits.Add(new Bit { Go = g, At = where, Way = way, Born = Time.time, Ends = Time.time + time, Size = size, Grow = grow, Falls = falls });
        }

        /// <summary>A flat ring that grows, for the healing staff.</summary>
        internal static void AddRing(Vector3 p) => AddBit("healring", p, new Vector3(0f, 0.4f, 0f), 1f, 0.5f, 6f, false);

        private static void Burst(string model, Vector3 p, int n, float speed, float size)
        {
            n = Detail.Much(n);
            for (int i = 0; i < n; i++) AddBit(model, p + UnityEngine.Random.insideUnitSphere, UnityEngine.Random.insideUnitSphere * speed + Vector3.up * (speed * 0.5f), 1.4f, UnityEngine.Random.Range(0.5f, 1f) * size, 0.02f, true);
        }

        /// <summary>A golden ring, or a patch of feathers, bursts into pieces that fly off and fall down.</summary>
        private static void Shatter(int i)
        {
            Vector3 c = SpotAt(i);
            bool ape = kind != Roc;
            int n = Mathf.Max(10, Detail.Much(ape ? 18 : 14));
            float wide = (ape ? 0.28f : 0.4f) * K.Scale;
            for (int k = 0; k < n; k++)
            {
                var way = Quaternion.Euler(0f, k * 360f / n, 0f) * Vector3.forward;
                way.y = UnityEngine.Random.Range(-0.25f, 0.35f);
                AddBit(ape ? k % 5 == 4 ? "gembit" : "ringbit" : k % 2 == 1 ? "feather" : "bfluff", c + way * wide, way * UnityEngine.Random.Range(7f, 13f) + Vector3.up * UnityEngine.Random.Range(3f, 9f), 2.2f, ape ? UnityEngine.Random.Range(0.9f, 1.5f) : UnityEngine.Random.Range(1f, 2f), 0.02f, true);
            }
            for (int k = 0; k < Detail.Much(6); k++) AddBit("bspark", c, UnityEngine.Random.insideUnitSphere * 12f, 0.7f, 1.1f, 0.02f, true);
            Sfx.Play("tink", c, 1f, 26f, 0.5f);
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

        /// <summary>fx: 0 = a boss got you, 1 = a web, 2 = something in the dungeon (one health), 3 = the same, two. from = where it came from.</summary>
        /// <summary>Something of the boss hit me.</summary>
        internal static void Struck(Vector3 from) => HurtMe(0, from);

        private static void HurtMe(int fx, Vector3 from = default(Vector3))
        {
            var pm = PlayerManager.instance;
            if (fx >= 2) { Dungeon.HitMe(fx - 1, from); return; }
            if (pm == null || Gym.Inside || StaticVariables.killed || StaticVariables.grabbed) return;
            if (fx == 1) { if (Time.time > slowUntil) Plugin.Show("You are stuck in a web! You can hardly move"); slowUntil = Time.time + 6f; return; }
            if (Time.time < safeUntil || !on) return;
            safeUntil = Time.time + 8f;
            Plugin.Show(K.Got);
            Records.ByBoss();
            if (pm.loadCurrentScene != null) pm.loadCurrentScene.ResetPlayer();
        }

        // ---- dangers: trees that shoot up, things that fly and burst, rings on the ground, and places you must leave ----

        private sealed class Hz { internal int Type, Fx, Phase, Owner; internal string Model, Mark; internal GameObject Go, MarkGo; internal Vector3 A, B, S; internal float T0, T1, T2, R, H; }
        private static readonly List<Hz> hz = new List<Hz>();

        internal static void Hazard(int type, string model, Vector3 a, Vector3 b, float t0, float t1, float t2, float r, float h, Vector3 scale, string mark, int fx)
        {
            if (hz.Count < 110) hz.Add(new Hz { Owner = Owner, Type = type, Model = model, Mark = mark, Fx = fx, A = a, B = b, S = scale, T0 = t0, T1 = t1, T2 = t2, R = r, H = h });
        }

        /// <summary>Whose danger the next ones are (a monster of the dungeon), 0 = nobody's.</summary>
        internal static int Owner;

        /// <summary>It is dead or was interrupted: its dangers are gone.</summary>
        internal static void Stop(int owner)
        {
            if (owner == 0) return;
            for (int i = hz.Count - 1; i >= 0; i--) if (hz[i].Owner == owner) { Away(hz[i].Go); Away(hz[i].MarkGo); hz.RemoveAt(i); }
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
                            z.Go.transform.SetPositionAndRotation(z.A, Quaternion.Euler(0f, Mathf.Repeat(Mathf.Abs(z.A.x * 37f + z.A.z * 91f), 360f), 0f));       // turned the same way for everyone
                            if (hits.TryGetValue(z.Model, out var wood)) foreach (var h in wood) Frost.Capsule(z.Go.transform, h.A, h.B, h.R);       // the trunk, the branches and the crown: all of it can be hooked
                        }
                        Sfx.Play("spikes", z.A, 1f, 40f, 0.5f);
                        Sfx.Play("rumble", z.A, 1f, 40f, 1.3f);
                        Burst("bleaf", Up(z.A, 4f), 8, 14f, 1.6f);
                        Burst("brock", Up(z.A, 1f), 4, 10f, 0.5f);
                        Dust(z.A, 9f);
                    }
                    float k = Mathf.Clamp01((now - z.T1) / 0.9f), gone = Mathf.Clamp01((now - z.T2) / 1.5f), wide = z.H * (0.35f + 0.65f * Sm(k)) * (1f - gone);
                    k = 1f - (1f - k) * (1f - k) * (1f - k);     // fast at first, then it settles, with a little shake
                    float tall = z.H * (0.04f + 0.96f * k + (k < 1f ? 0.03f * Mathf.Sin(k * 30f) * (1f - k) : 0f)) * (1f - gone);
                    if (z.Go != null) z.Go.transform.localScale = new Vector3(wide, tall, wide);
                    if (have && now < z.T1 + 0.5f && d < z.R && head.y < z.A.y + z.H * 0.9f && head.y > z.A.y - 2f) HurtMe(z.Fx, z.A);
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
                    if (have && Vector3.Distance(head, z.B) < z.R) HurtMe(z.Fx, z.A);
                    Sfx.Play(z.Fx == 1 ? "splat" : z.Model == "banana" ? "blast" : "slam", z.B, 1f, 14f, z.Model == "banana" ? 1.5f : 1.1f);
                    Burst(z.Model == "banana" ? "bspark" : z.Model == "brock" || z.Model == "bbone" ? "bdust" : "bfluff", Up(z.B, 1f), z.Model == "bbone" ? 2 : 6, 8f, z.R * 0.25f);
                    if (z.Model != "bbone") Dust(z.B, z.R);
                    done = true;
                }
                else if (z.Type == Ring)
                {
                    float at = z.R * (now - z.T0);
                    if (have && Mathf.Abs(d - at) < 1.7f && head.y < z.A.y + z.H && head.y > z.A.y - 3f) HurtMe(z.Fx, z.A);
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
                        else if (z.Model == "earthspike") { Sfx.Play("stonespike", z.A, 1f, 70f, UnityEngine.Random.Range(0.8f, 1.15f)); Burst("brock", Up(z.A, 2f), 5, 16f, 2.2f); Dust(z.A, z.R * 1.5f); }
                        else if (z.Model == "bpool") Sfx.Play("sizzle", z.A, 0.8f, 10f, 1f);
                        else if (z.Fx >= 2 && z.R < 3f) Sfx.Play("throw", z.A, 0.6f, 4f, 1.6f);
                        else { Sfx.Play("slam", z.A, 1f, 20f, 0.8f); for (int k = 0; k < 5; k++) Dust(z.A + UnityEngine.Random.insideUnitSphere * (z.R * 0.7f), z.R * 0.6f); }
                    }
                    float grow = Mathf.Clamp01((now - z.T1) / 0.15f) * Mathf.Clamp01((z.T2 - now) / 0.2f);
                    if (z.Go != null) z.Go.transform.localScale = new Vector3(z.S.x, z.S.y * (z.Model == "bolt" ? 1f : grow), z.S.z);
                    if (have && d < z.R && head.y < z.A.y + z.H && head.y > z.A.y - 3f) HurtMe(z.Fx, z.A);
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
            Away(root); Away(bar); Away(thread);
            root = bar = thread = null;
            barFill = null;
            part.Clear();
            for (int i = 0; i < Segs; i++) { Away(seg[i]); seg[i] = null; segModel[i] = null; }
            FellTrees();
        }

        /// <summary>His trees go back into the ground.</summary>
        private static void FellTrees()
        {
            foreach (var z in hz) if (z.Type == Tree && z.T2 > Time.time) z.T2 = Time.time;
            groveMade = false;
            Away(load);
            load = null;
            OwnGone();
        }

        private static string SegWants(int i)
        {
            if (i == Segs - 1) return "wyrmtail";
            for (int k = 0; k < 4; k++) if (GuardSeg[k] == i) return health[k] > 0 ? "wyrmarm" : "wyrmseg";
            return "wyrmseg";
        }

        /// <summary>His jungle: nine giant trees around his place. Everyone works out the same ones from where that is.</summary>
        private static void Grove(float when, bool erupt)
        {
            if (groveMade) return;
            groveMade = true;
            rs = unchecked((uint)Mathf.FloorToInt(home.x) * 73856093u ^ (uint)Mathf.FloorToInt(home.z) * 19349663u);
            for (int i = 0; i < 9; i++)
            {
                float a = (i * 40f + Rr() * 22f) * Mathf.PI / 180f, d = 24f + Rr() * 22f, h = 32f + Rr() * 10f;
                var p = new Vector3(home.x + Mathf.Sin(a) * d, home.y, home.z + Mathf.Cos(a) * d);
                p.y = FloorAt(p, home.y);
                Hazard(Tree, "jtree", p, p, Time.time, erupt ? when + 0.2f + i * 0.16f : when - 5f, Time.time + 1e6f, 4.5f, h, Vector3.one, "bmark", 0);
            }
        }

        /// <summary>Three of his trees to swing through: the one closest to him, one on the way, and the one closest to you. False = not enough trees.</summary>
        private static bool SwingPlan(Vector3 to)
        {
            var trees = new List<KeyValuePair<Vector3, float>>();
            foreach (var z in hz) if (z.Type == Tree && Time.time > z.T1 + 2f && Time.time < z.T2) trees.Add(new KeyValuePair<Vector3, float>(z.A, z.H));
            var goal = new[] { pos, Vector3.Lerp(pos, to, 0.5f), to };
            Ruins.Trees(goal[1], 60f, 26f, trees);       // and the big trees of the map itself
            var pick = new[] { -1, -1, -1 };
            for (int k = 0; k < 3; k++)
                for (int i = 0; i < trees.Count; i++)
                    if (i != pick[0] && i != pick[1] && (pick[k] < 0 || Flat(trees[i].Key, goal[k]) < Flat(trees[pick[k]].Key, goal[k]))) pick[k] = i;
            if (pick[1] < 0) return false;
            if (pick[2] < 0) pick[2] = pick[0];
            for (int k = 0; k < 3; k++) sw[k] = Up(trees[pick[k]].Key, Mathf.Min(trees[pick[k]].Value * 0.8f, 40f) - 21f);      // he hangs under a branch by one arm
            return true;
        }

        /// <summary>Other graphics: it is built again.</summary>
        internal static void Redo()
        {
            if (root == null || dying > 0f) return;
            Away(root); Away(bar);
            root = bar = null;
            part.Clear();
            for (int i = 0; i < Segs; i++) { Away(seg[i]); seg[i] = null; }
        }

        private static bool BuildIt()
        {
            part.Clear();
            root = Build(K.Model, K.Groups, part);
            if (root == null) return false;
            root.transform.position = shown;
            root.transform.localScale = Vector3.one * K.Scale;
            bar = Frost.Bar(K.Bar, out barFill);
            for (int i = 0; i < 4; i++) legShown[i] = true;
            trail.Clear();
            return true;
        }

        private static Vector3 SpotAt(int i)
        {
            var w = Spots[i];
            if (kind == Wyrm)
            {
                var s = seg[i == Core ? Segs - 1 : GuardSeg[i]];
                return s != null ? s.transform.TransformPoint(w.At) : Up(shown, -50f);
            }
            return part.TryGetValue(w.G, out var tr) && tr != null ? tr.TransformPoint(w.At) : shown;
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
            if (which != Ripper && which != Jack) where = Forest.Free(where, 9f);
            home = where;
            var away = new Vector3(where.x - caller.x, 0f, where.z - caller.z);
            away = away.magnitude > 2f ? away.normalized : Vector3.forward;
            strength = Frost.Size(Beasts.Now + 2);
            for (int i = 0; i < 5; i++) { health[i] = Most(i); had[i] = true; }
            helped.Clear();
            raged = false;
            lastAct = target = want = -1;
            on = true;
            born = Time.time;
            orbit = 0f;
            gy = home.y;
            pos = shown = home;
            if (Own) OwnStart();
            if (kind == Monkey) { pos = home + away * 150f; pos.y = FloorAt(pos, home.y); shown = pos; }
            if (Like == Roc || which == Widow) pos = shown = Up(home, which != Widow ? 150f : 70f);
            if (which == Wyrm || which == Kraken || which == Golem) pos = shown = Up(home, which != Wyrm ? -22f : -10f);
            yaw = facing = YawOf(-away);
            if (which == Ripper) { pos = shown = new Vector3(0f, home.y, -560f); yaw = facing = 0f; }       // outside, behind the back wall
            if (which == Jack) { JkWake(0f, out pos, out yaw); shown = pos; facing = yaw; }      // asleep in his house
            Away(root); Away(bar);
            root = bar = null;
            FellTrees();
            Begin(Arrive, home);
            nextAttack = born + Length[kind][Arrive] + 1f;
            Link.Announce(K.Arrives);
        }

        internal static void Weaken(int percent)
        {
            if (!Games.Host || !on) return;
            if (kind == Jack) { JackWeaken(); Plugin.Say("The Giant Lumberjack: on to the next part of the fight"); return; }
            if (kind == Golem) { if (percent > 50) health[Core] = 1; }
            else for (int i = Own ? Core : 0; i < 5; i++) if (health[i] > 0) health[i] = Mathf.Max(1, health[i] * (100 - Mathf.Clamp(percent, 0, 99)) / 100);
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
            if (!on || spot < 0 || spot > Core || health[spot] <= 0 || !Own && (spot == Core) != (GuardsLeft == 0)) return;
            helped.Add(by);
            health[spot] = Mathf.Max(0, health[spot] - Mathf.Max(1, amount));
            if (spot == Core && !raged && health[Core] > 0 && health[Core] < Most(Core) / 2)
            {
                raged = true;                            // once
                health[Core] = Mathf.Max(health[Core], Most(Core) * 2 / 5);
                if (!Own) health[0] = health[1] = Most(0) * 3 / 5;
                Begin(Roar, pos);
                nextAttack = Time.time + Length[kind][Roar] + 0.5f;
                if (kind == Widow && !Titans.Hidden) for (int i = 0; i < 3 && Plugin.Alive().Count < 10; i++) Spawner.Make("Crawler");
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
            Progress.WonFrost(K.Stat, K.Name);           // the reward is for every player in the server, also those who never got a cut in
            Link.SendOwn("beastwin", kind);
        }

        private static bool Hunt(Ruins.Ruin found) { if (found != null) prey = found; return found != null; }
        private static Vector3 Roof(float over) => prey != null ? new Vector3(prey.At.x, prey.At.y + prey.Half.y + over, prey.At.z) : Up(home, 10f);

        private static void WalkTo(Vector3 to, float speed, float dt)
        {
            if (kind != Ripper && Flat(to, pos) > 12f) to = Ways.Corner(1, pos, to);          // the game's own way there. The Wall Ripper goes through houses
            var way = new Vector3(to.x - pos.x, 0f, to.z - pos.z);
            float d = way.magnitude;
            if (d < 0.5f) return;
            way /= d;
            bool walls = kind == Golem || kind == Samurai;           // they go around walls. The Monkey King and the Widow Queen break what stands in their way, and the Lumberjack lives in the forest
            if (walls && d > 3f) way = Ahead(Ways.Steer(1, pos, to));
            yaw = YawOf(way);
            if (!(kind == Jack && act == JSpin)) speed *= Mathf.Clamp(1.25f - Mathf.Abs(Mathf.DeltaAngle(facing, yaw)) / 80f, 0.12f, 1f);      // first it has to turn around
            var next = pos + way * Mathf.Min(speed * dt, d);
            pos = walls ? Ways.Step(1, pos, next) : next;
            flat = way;
        }

        private static void Lead(float dt)
        {
            float now = Time.time, t = now - actAt;
            if (now > nextTarget)
            {
                nextTarget = now + 1.5f;
                float near = 1e9f, crowd = Frost.Size(Beasts.Now + 2);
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
                    for (int i = kind == Golem ? 5 : Own ? Core : 0; i < 5; i++) if (health[i] > 0) health[i] = Mathf.Max(1, Mathf.RoundToInt(health[i] * crowd / strength));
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
            float d = Flat(T, pos), speed = (raged ? 1.35f : 1f) * (Frost.HardOf(Beasts.Now + 2) ? 1.2f : 1f);
            if (now > nextGround) { nextGround = now + 0.2f; gy = FloorAt(pos, Like == Roc || act == Arrive ? home.y : gy); }
            if (act >= 0 && t > ActLength(act)) { lastAct = act; act = -1; nextAttack = now + (raged ? 1f : 2.2f) * (Frost.HardOf(Beasts.Now + 2) ? 0.6f : 1f); from = pos; }
            if (Like == Roc) orbit += (raged ? 0.5f : 0.35f) * dt;
            int a = act, pick = -1;
            float r = UnityEngine.Random.value;
            if (Own)
            {
                var goal = T;
                pick = OwnLead(dt, T, has, d, speed, O, ref goal);
                if (pick >= 0) Begin(pick, goal);
                if (now > nextSend) SendState(false);
                return;
            }
            if (kind == Monkey)
            {
                if (a == Arrive)
                {
                    if (t < 4.4f) { var p = Vector3.Lerp(from, home, Mathf.SmoothStep(0f, 1f, t / 4.4f)); pos = new Vector3(p.x, gy, p.z); yaw = YawOf(home - from); }
                    else { float q = (t - 4.4f) / 0.8f; pos = Up(home, t < 5.2f ? 56f * q * (1f - q) : 0f); }
                }
                else if (a == A3) { float q = Mathf.Clamp01((t - 0.5f) / 1.1f); pos = Up(Vector3.Lerp(from, aim, q), 40f * q * (1f - q)); }
                else if (a == A5)                        // up into a tree, from tree to tree like on a rope, and down on you
                {
                    var was = pos;
                    if (t < 1f) { float q = Sm(t); pos = Up(Vector3.Lerp(from, sw[0], q), 32f * q * (1f - q)); }
                    else if (t < 3.6f) { int k = t < 2.3f ? 0 : 1; float q = Sm((t - (k == 1 ? 2.3f : 1f)) / 1.3f); pos = Up(Vector3.Lerp(sw[k], sw[k + 1], q), -9f * Mathf.Sin(q * Mathf.PI)); }
                    else if (t < 4.8f) pos = Up(sw[2], Mathf.Sin((t - 3.6f) * 4f) * 0.6f);
                    else { float q = Mathf.Clamp01(t - 4.8f); pos = Up(Vector3.Lerp(sw[2], aim, q * q), 24f * q * (1f - q)); }
                    var way = t > 3.6f && t < 4.8f ? aim - pos : pos - was;
                    way.y = 0f;
                    if (way.magnitude > 0.02f) yaw = YawOf(way);
                }
                else if (a == A6) yaw = YawOf((t < 1f && prey != null ? prey.At : aim) - pos);
                else if (a < 0)
                {
                    pos.y = gy;
                    if (has && d > 3f) yaw = YawOf(T - pos);
                    if (want == A6)                      // to the house or tree that he is going to throw
                    {
                        if (now > wantUntil || prey == null) want = -1;
                        else if (Flat(prey.At, pos) > 10f + Mathf.Min(Mathf.Max(prey.Half.x, prey.Half.z), 6f)) WalkTo(prey.At, 14f * speed, dt);
                        else { want = -1; pick = A6; }
                    }
                    else if (want == A2)                 // he needs bananas: to the nearest tree first
                    {
                        var tree = NearestTree(pos);
                        if (tree == null) want = -1;
                        else if (Flat(tree.A, pos) > 11f) WalkTo(tree.A, 12f * speed, dt);
                        else { want = -1; pick = A2; }
                    }
                    else if (now < nextAttack || !has) { if (has && d > 22f) WalkTo(T, 9f * speed, dt); }
                    else if (Length[kind][A6] > 0f && lastAct != A6 && UnityEngine.Random.value < 0.3f && Hunt(Ruins.Near(pos, 45f, Ruins.Tree | Ruins.House | Ruins.Other, 4f))) { want = A6; wantUntil = now + 5f; }
                    else if (d < 15f && lastAct != A4 && r < 0.5f) pick = A4;
                    else if (Length[kind][A5] > 0f && lastAct != A5 && UnityEngine.Random.value < 0.4f && SwingPlan(T)) pick = A5;
                    else if (kind != Monkey && lastAct != A2 && r < 0.5f) pick = A2;
                    else if (kind == Monkey && Trees > 0 && lastAct != A2 && r < 0.6f) want = A2;
                    else if (d > 26f && r < 0.85f) pick = A3;
                    else pick = lastAct != A1 ? A1 : raged ? Roar : A3;
                }
            }
            else if (Like == Roc)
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
                else if (a == A6)                        // on the highest roof around, then off again
                {
                    var top = Roof(5f);
                    pos = t < 1.5f ? Vector3.Lerp(from, top, Sm(t / 1.5f)) : t < 4.8f ? top : Vector3.Lerp(top, O, Sm((t - 4.8f) / 1.2f));
                    yaw = YawOf(t < 1.5f ? top - from : aim - pos);
                }
                else
                {
                    pos = Vector3.Lerp(pos, O, 1f - Mathf.Exp(-1.5f * dt));
                    yaw = YawOf(new Vector3(-Mathf.Sin(orbit), 0f, Mathf.Cos(orbit)));
                    if (a < 0 && now > nextAttack && has) pick = lastAct != A6 && UnityEngine.Random.value < 0.28f && Hunt(Ruins.Tallest(home, 75f)) ? A6 : r < 0.35f ? A1 : r < 0.6f ? A2 : r < 0.85f ? A3 : A4;
                }
            }
            else if (kind == Wyrm)
            {
                if (a == Arrive || a == A1 || a == A6)
                {
                    if (t < 1.2f) { var p = Vector3.Lerp(from, aim, Mathf.SmoothStep(0f, 1f, t)); pos = new Vector3(p.x, gy - 10f, p.z); }
                    else if (t < 2f) pos = Up(aim, -10f + 42f * Mathf.SmoothStep(0f, 1f, (t - 1.2f) / 0.8f));
                    else { float q = Mathf.Clamp01((t - 2f) / 1.4f); pos = Up(aim + flat * (34f * q), 32f - 42f * q * q); }
                    yaw = YawOf(flat);
                }
                else if (a == A2)
                {
                    pos.y = gy + (t < 0.6f ? -10f + 26f * Mathf.SmoothStep(0f, 1f, t / 0.6f) : t < 2.3f ? 16f : 16f - 26f * Mathf.SmoothStep(0f, 1f, (t - 2.3f) / 0.7f));
                    yaw = YawOf(aim - pos);
                }
                else if (a == A3)
                {
                    float a0 = Mathf.Atan2(from.z - aim.z, from.x - aim.x) + 1.2f * t;
                    var c = new Vector3(aim.x + Mathf.Cos(a0) * 26f, gy - 0.5f, aim.z + Mathf.Sin(a0) * 26f);
                    yaw = YawOf(c - pos);
                    pos = Vector3.Lerp(from, c, Mathf.SmoothStep(0f, 1f, t / 0.6f));
                }
                else if (a == HurtAct) { WalkTo(pos + flat * 10f, 4f, dt); pos.y = Mathf.Lerp(pos.y, gy + 2.5f, 3f * dt); }
                else if (a < 0)
                {
                    pos.y = Mathf.Lerp(pos.y, gy - 10f, 3f * dt);
                    if (has && d > 12f) WalkTo(T, 12f * speed, dt);
                    if (now > nextAttack && has && lastAct != A6 && UnityEngine.Random.value < (d < 34f ? 0.3f : 0.02f) && Hunt(Ruins.Near(T, 26f, Ruins.Tree | Ruins.House | Ruins.Other, 3f))) pick = A6;
                    else if (now > nextAttack && has && d < 34f) pick = r < 0.4f ? A1 : r < 0.6f ? A2 : r < 0.85f ? A3 : A4;
                }
            }
            else
            {
                if (a == Arrive) pos = Up(home, 70f * (1f - Mathf.SmoothStep(0f, 1f, t / 3.5f)));
                else if (a == A2) { float q = Mathf.Clamp01(t - 0.4f); pos = Up(Vector3.Lerp(from, aim, q), 36f * q * (1f - q)); }
                else if (a == A6)                        // up on a roof, and from there down on you
                {
                    var top = Roof(0f);
                    if (t < 1.4f) { float q = Mathf.Clamp01(t - 0.4f); pos = Up(Vector3.Lerp(from, top, q), 40f * q * (1f - q)); }
                    else if (t < 4f) pos = top;
                    else { float q = Mathf.Clamp01(t - 4f); pos = Up(Vector3.Lerp(top, aim, q), 24f * q * (1f - q)); }
                    yaw = YawOf((t < 1.4f ? top : aim) - pos);
                }
                else if (a < 0)
                {
                    pos.y = gy;
                    if (has && d > 3f) yaw = YawOf(T - pos);
                    if (now < nextAttack || !has) { if (has && d > 20f) WalkTo(T, 11f * speed, dt); }
                    else if (lastAct != A6 && UnityEngine.Random.value < 0.28f && Hunt(Ruins.Near(T, 45f, Ruins.House | Ruins.Other | Ruins.Big, 4f)) && prey.Half.x < 25f && prey.Half.z < 25f) pick = A6;
                    else if (lastAct == A1 && r < 0.7f) pick = A2;
                    else if (d < 16f && lastAct != A3 && r < 0.6f) pick = A3;
                    else pick = r < 0.4f ? A1 : r < 0.65f && d > 14f ? A2 : r < 0.85f ? A4 : A3;
                }
            }
            if (pick >= 0)
            {
                var to = T;
                if (kind == Wyrm && pick == A6 && prey != null) { to = prey.At; to.y = gy; }
                else if (!(Like == Roc && pick == A1)) to.y = FloorAt(T, T.y - 1.5f);
                Begin(pick, to);
            }
            if ((Like == Monkey || kind == Widow) && now > nextWreck && pos.y < gy + 3f) { nextWreck = now + 0.25f; Ruins.Smash(Up(pos, 3f), Like == Monkey ? 4.5f : 5f, 2); }      // it walks right through them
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

        internal static void Push(Vector3 by)
        {
            var pm = PlayerManager.instance;
            if (pm == null || pm.player == null) return;
            var body = pm.player.GetComponent<CharacterController>();
            if (body == null) body = pm.player.GetComponentInParent<CharacterController>();
            if (body != null && body.enabled) body.Move(by);
        }

        /// <summary>It tears a house or a tree out, holds it over its head, and throws it.</summary>
        private static void TearOut(Vector3 body, Vector3 hands)
        {
            if (act != A6) { if (load != null) { Away(load); load = null; } return; }
            string what = Ruins.Last == Ruins.Tree ? "trunk" : "lump";
            if (Cue(0, 0.8f)) { Ruins.Fell(prey); Sfx.Play("roar", body, 1f, 80f, K.Pitch); }
            if (Cue(1, 0.95f)) { Away(load); load = Thing(what); if (load != null) load.transform.localScale = Vector3.one * 5f; }
            if (load != null) load.transform.SetPositionAndRotation(hands, Quaternion.Euler(0f, facing, 0f));
            if (Cue(2, 2f)) { Away(load); load = null; Throw(what, hands, aim, 1.4f, 9f, 7f, 5f, "bmark", 0); }
            if (!Cue(3, 3.4f)) return;
            for (int i = 0; i < 6; i++) AddBit(what == "trunk" ? "bleaf" : "lump", Up(aim, 2f), UnityEngine.Random.insideUnitSphere * 14f + Vector3.up * 8f, 1.6f, 1.4f, 0.1f, true);
            Dust(aim, 12f);
            Ruins.Smash(Up(aim, 2f), 8f, 3);
        }

        private static void Acting(Vector3 head, bool have, float dt)
        {
            float now = Time.time, t = now - actAt;
            Vector3 body = Up(shown, K.Middle);
            int n;
            if (act == Roar && Cue(7, 0f)) Sfx.Play("roar", body, 1f, 80f, K.Pitch);
            if (act == HurtAct && Cue(7, 0f)) Sfx.Play("pain", body, 1f, 60f, K.Pitch);
            if (Own) { OwnActing(head, have); return; }
            if (kind == Monkey)
            {
                if (act == Arrive)
                {
                    if (Cue(0, 0f)) Sfx.Play("roar", body, 1f, 250f, K.Pitch);
                    if (kind == Monkey && Cue(2, 3f)) Grove(actAt + 5.2f, true);   // the circles show where his trees will come up
                    if (Cue(3, 5.5f) && Games.Host) foreach (var z in hz.ToArray()) if (z.Type == Tree) Ruins.Smash(Up(z.A, 2f), 3f, 1);        // they come up through the houses
                    if (Cue(1, 5.2f))
                    {
                        Ruins.Smash(Up(home, 2f), 14f, 6);
                        RingAt(home);
                        Sfx.Play("slam", home, 1f, 80f, 0.6f);
                        Sfx.Play("blast", home, 1f, 80f, 0.5f);
                        for (int i = 0; i < 10; i++) Dust(home + Ahead(i * 36f) * 9f, 9f);
                        Burst("brock", home, 10, 16f, 0.8f);
                    }
                }
                else if (act == Roar) { for (int i = 0; i < 3; i++) if (Cue(i, 0.7f + i * 0.5f)) { RingAt(shown); Sfx.Play("slam", shown, 1f, 50f, 0.9f); } }
                else if (act == A1)                      // a slam shakes the bananas out of his trees
                {
                    if (Cue(0, 0.25f))
                        foreach (var z in hz.ToArray())
                        {
                            if (z.Type != Tree || now < z.T1 + 1f || now > z.T2) continue;
                            rs = unchecked((uint)(seq * 7919) + (uint)Mathf.FloorToInt(z.A.x) * 31u + (uint)Mathf.FloorToInt(z.A.z) * 17u);
                            for (int k = 0; k < (raged ? 3 : 2); k++)
                            {
                                Vector3 to = Around(z.A, 4f, 16f), top = Up(Vector3.Lerp(z.A, to, 0.4f), z.H * 0.72f);
                                float wait = 1.1f + Rr() * 0.9f;
                                to.y = FloorAt(to, z.A.y);
                                Hazard(Shot, "banana", top, to, actAt + wait, actAt + wait + 1.1f, 0f, 4.5f, 1f, Vector3.one * 2.6f, "bmark", 0);
                            }
                        }
                    if (Cue(1, 1.1f)) { Ruins.Smash(Up(shown, 2f), 11f, 4); RingAt(shown); Sfx.Play("slam", shown, 1f, 60f, 0.7f); Dust(shown, 12f); Burst("brock", shown, 6, 12f, 0.6f); }
                }
                else if (act == A2)
                {
                    n = raged ? 5 : 3;
                    for (int i = 0; i < n; i++) if (Cue(i, 1f + i * 0.45f)) Throw("banana", SpotAt(0), i == 0 ? aim : Around(aim, 3f, 12f), 1.3f, 5.5f, 9f, 2.6f, "bmark", 0);
                }
                else if (act == A3)
                {
                    if (Cue(0, 0f)) Hazard(Zone, null, aim, aim, now, actAt + 1.6f, actAt + 1.85f, 8f, 8f, Vector3.one, "bmark", 0);
                    if (Cue(1, 1.6f)) { RingAt(aim); Ruins.Smash(Up(aim, 2f), 10f, 4); }
                }
                else if (act == A4 && Cue(0, 0.8f))
                {
                    Sfx.Play("throw", body, 1f, 30f, 0.6f);
                    for (int i = 0; i < 8; i++) Dust(shown + Ahead(i * 45f) * 11f, 5f);
                    if (have && Flat(head, shown) < 14f && head.y < shown.y + 5.5f) HurtMe(0);
                }
                else if (act == A5)
                {
                    if (Cue(0, 0f)) { Hazard(Zone, null, aim, aim, now, actAt + 5.8f, actAt + 6.05f, 8f, 8f, Vector3.one, "bmark", 0); Sfx.Play("roar", body, 1f, 120f, 1.1f); }
                    for (int i = 0; i < 3; i++) if (Cue(1 + i, 3.8f + i * 0.35f)) Throw("banana", SpotAt(0), i == 0 ? aim : Around(aim, 3f, 10f), 1.2f, 5.5f, 6f, 2.6f, "bmark", 0);
                    for (int i = 0; i < 3; i++) if (Cue(4 + i, 1f + i * 1.3f)) { Burst("bleaf", Up(shown, 20f), 6, 10f, 1.4f); Sfx.Play("throw", body, 0.8f, 40f, 0.5f); }
                    if (Cue(8, 5.8f)) { Ruins.Smash(Up(aim, 2f), 10f, 4); RingAt(aim); Sfx.Play("slam", aim, 1f, 60f, 0.7f); Dust(aim, 12f); }
                }
                TearOut(body, Up(Vector3.Lerp(SpotAt(0), SpotAt(1), 0.5f), 4f));
                if (moved > 3f && shown.y < gy + 1f && now > nextStep) { nextStep = now + 0.32f; Sfx.Play("step", shown, 0.8f, 25f, 0.8f); Dust(shown, 4f); }
            }
            else if (Like == Roc)
            {
                if (act == Arrive && Cue(0, 0f)) Sfx.Play("roar", shown, 1f, 250f, K.Pitch);
                if (act == A6)                           // it sits on a roof, screeches, and feathers rain down all around you
                {
                    if (Cue(0, 1.5f)) { Sfx.Play("slam", shown, 1f, 60f, 0.8f); for (int i = 0; i < 8; i++) Dust(shown + Ahead(i * 45f) * 7f, 6f); }
                    if (Cue(1, 1.7f)) Sfx.Play("roar", shown, 1f, 150f, K.Pitch);
                    for (int i = 0; i < 3; i++) if (Cue(2 + i, 2.1f + i * 0.8f)) for (int k = 0; k < (raged ? 9 : 6); k++) Throw("feather", Up(shown, 3f), k == 0 ? aim : Around(aim, 3f, 9f + i * 6f), 1.1f, 3.2f, 6f, 4f, "zmark", 0);
                    if (Cue(6, 4.8f)) { Sfx.Play("launch", shown, 1f, 80f, 0.7f); Ruins.Fell(prey); }
                }
                if (act == A1 && Cue(1, 1.7f)) Ruins.Smash(shown, 7f, 3);
                if (act == A1) { if (Cue(0, 0.4f)) Sfx.Play("launch", shown, 1f, 80f, 0.7f); if (have && t > 1f && t < 2.3f && Vector3.Distance(head, shown) < 9f) HurtMe(0); }
                else if (act == A2) { n = raged ? 10 : 7; for (int i = 0; i < n; i++) if (Cue(i, 0.8f + i * 0.16f)) Throw("feather", shown, i == 0 ? aim : Around(aim, 2f, 10f), 0.8f, 3.2f, 1.5f, 4f, "zmark", 0); }
                else if (act == A3)
                {
                    if (Cue(1, 1.75f)) Ruins.Smash(Up(aim, 2f), 12f, 3);
                    n = raged ? 12 : 8;
                    if (Cue(0, 0.3f)) { Sfx.Play("charge", shown, 1f, 120f, 1f); for (int i = 0; i < n; i++)
                        {
                            Vector3 to = i == 0 ? aim : Around(aim, 5f, 23f);
                            Place("bolt", to, actAt + 1.6f + i * 0.22f, 0.45f, 4.5f, 90f, new Vector3(3f, 1.6f, 3f), "zmark");
                        }
                    }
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
                bool under = shown.y < gy - 3f;
                if (under && moved > 2f && now > nextDust) { nextDust = now + 0.22f; Dust(new Vector3(shown.x, gy + 0.3f, shown.z), 5f); }
                if (have && !under && Vector3.Distance(head, shown) < 6f) HurtMe(0);
                if (!under && act == A3 && Games.Host && now > nextWreck) { nextWreck = now + 0.3f; Ruins.Smash(Up(shown, 2f), 5f, 2); }
                if (act == Arrive || act == A1 || act == A6)
                {
                    if (Cue(2, 1.2f)) Ruins.Smash(Up(aim, 2f), act == A6 ? 5f : 8f, 4);
                    if (act == A6 && Cue(3, 1.3f)) for (int i = 0; i < (raged ? 9 : 6); i++) Throw(Ruins.Last == Ruins.Tree ? "trunk" : "lump", Up(aim, 14f), Around(aim, 9f, 26f), 1.3f + i * 0.12f, 5f, 7f, 2.4f, "bmark", 0);        // pieces of it rain down
                    if (Cue(0, 0f)) { Hazard(Zone, null, aim, aim, now, actAt + 1.2f, actAt + 1.7f, 7.5f, 36f, Vector3.one, "bmark", 0); Sfx.Play("rumble", aim, 1f, 60f, 1f); }
                    if (Cue(1, 1.2f)) { Sfx.Play("blast", aim, 1f, 80f, 0.6f); Sfx.Play("roar", aim, 1f, 80f, K.Pitch); Burst("brock", aim, 14, 18f, 0.9f); for (int i = 0; i < 8; i++) Dust(aim + Ahead(i * 45f) * 6f, 10f); }
                }
                else if (act == A2) { n = raged ? 5 : 3; for (int i = 0; i < n; i++) if (Cue(i, 1.1f + i * 0.3f)) Throw("brock", Up(shown, 2f), i == 0 ? aim : Around(aim, 3f, 12f), 1.2f, 5f, 8f, 2.2f, "bmark", 0); }
                else if (act == A4 && Cue(1, 1.9f)) Ruins.Smash(Up(aim, 2f), 9f, 4);
                else if (act == A4 && Cue(0, 0f)) { Hazard(Zone, null, aim, aim, now, actAt + 1.8f, actAt + 2.4f, 10f, 3.2f, Vector3.one, "bmark", 0); Sfx.Play("rumble", aim, 1f, 60f, 1.2f); }
            }
            else
            {
                if (act == Arrive && Cue(0, 3.5f)) { Sfx.Play("slam", home, 1f, 60f, 1f); Dust(home, 10f); Sfx.Play("growl", body, 1f, 80f, K.Pitch); }
                if (act == A1) { n = raged ? 5 : 3; for (int i = 0; i < n; i++) if (Cue(i, 0.8f + i * 0.4f)) Throw("bweb", body + Ahead(facing) * 5f, i == 0 ? aim : Around(aim, 3f, 11f), 1f, 4.5f, 4f, 2.5f, "gmark", 1); }
                else if (act == A2)
                {
                    if (Cue(0, 0f)) Hazard(Zone, null, aim, aim, now, actAt + 1.4f, actAt + 1.65f, 7f, 7f, Vector3.one, "bmark", 0);
                    if (Cue(1, 1.4f)) { Dust(aim, 10f); Ruins.Smash(Up(aim, 2f), 7f, 3); }
                }
                else if (act == A6)                      // from the roof: webs in a fan, then she drops on you and the house gives way
                {
                    if (Cue(0, 1.4f)) { Sfx.Play("slam", shown, 1f, 40f, 1.2f); Dust(shown, 9f); Sfx.Play("growl", body, 1f, 80f, K.Pitch); }
                    n = raged ? 7 : 5;
                    for (int i = 0; i < n; i++) if (Cue(1 + i, 1.8f + i * 0.3f)) Throw("bweb", body + Ahead(facing) * 5f, i == 0 ? aim : Around(aim, 3f, 12f), 1.1f, 4.5f, 4f, 2.5f, "gmark", 1);
                    if (Cue(10, 3.4f)) Hazard(Zone, null, aim, aim, now, actAt + 5f, actAt + 5.25f, 8f, 7f, Vector3.one, "bmark", 0);
                    if (Cue(11, 4f)) Ruins.Fell(prey);
                    if (Cue(12, 5f)) { Dust(aim, 12f); Sfx.Play("slam", aim, 1f, 50f, 0.9f); Ruins.Smash(Up(aim, 2f), 7f, 3); }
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

        /// <summary>What makes them look alive between attacks: sparks around the Roc, the thread of the Widow, sand that runs off the Wyrm.</summary>
        private static void Extras()
        {
            float now = Time.time;
            if (kind == Widow)                           // she comes down on a thread
            {
                bool hangs = act == Arrive && now - actAt < 3.6f;
                if (hangs && thread == null) thread = Thing("bfluff");
                if (!hangs && thread != null) { Away(thread); thread = null; }
                if (hangs && thread != null)
                {
                    float len = home.y + 80f - shown.y;
                    thread.transform.SetPositionAndRotation(Up(shown, 8f + len / 2f), Quaternion.identity);
                    thread.transform.localScale = new Vector3(0.35f, len, 0.35f);
                }
            }
            if (now < nextExtra) return;
            nextExtra = now + (raged ? 0.09f : 0.16f);
            if (kind == Dragon) AddBit(UnityEngine.Random.value < 0.67f ? "bspark" : "burst", Up(shown, 7f) + UnityEngine.Random.insideUnitSphere * 6f, new Vector3(0f, 3f, 0f), 0.8f, raged ? 1.2f : 0.7f, 0.05f, false);
            else if (kind == Samurai) AddBit("bfluff", Up(shown, 2f) + UnityEngine.Random.insideUnitSphere * 4f, new Vector3(0f, 2.5f, 0f), 1.2f, raged ? 1.2f : 0.7f, 0.6f, false);
            else if (kind == Golem && moved > 1f) AddBit("brock", Up(shown, 8f) + UnityEngine.Random.insideUnitSphere * 5f, new Vector3(0f, -2f, 0f), 0.9f, 0.35f, 0.02f, true);
            else if (kind == Roc)                        // the storm it carries
            {
                if (part.TryGetValue(UnityEngine.Random.value < 0.5f ? 'v' : 'u', out var wing) && wing != null)
                    AddBit("bspark", wing.TransformPoint(new Vector3(UnityEngine.Random.Range(-1.5f, 1.5f), 0f, UnityEngine.Random.Range(-0.6f, 0.2f))), Up(UnityEngine.Random.insideUnitSphere * 3f, -4f), 0.7f, raged ? 1.3f : 0.8f, 0.02f, true);
                if (raged && UnityEngine.Random.value < 0.33f) AddBit("bfluff", shown + UnityEngine.Random.insideUnitSphere * 9f, UnityEngine.Random.insideUnitSphere * 6f, 0.8f, 2f, 3f, false);
            }
            else if (kind == Wyrm && shown.y > gy - 1f && moved > 2f)
            {
                var s = seg[UnityEngine.Random.Range(0, Segs)];
                if (s != null) Dust(Up(s.transform.position, -1f), 5f);
            }
            else if (kind == Monkey && raged && UnityEngine.Random.value < 0.5f) AddBit("bspark", SpotAt(4) + UnityEngine.Random.insideUnitSphere * 2f, new Vector3(0f, 3f, 0f), 0.6f, 0.9f, 0.02f, false);
            else if (kind == Widow && raged) AddBit("bgoo", Up(shown, 3f) + UnityEngine.Random.insideUnitSphere * 4f, new Vector3(0f, -6f, 0f), 0.7f, 0.7f, 0.02f, true);
        }

        private static readonly float[] ArmTurn = { 40f, -40f, 85f, -85f, 125f, -125f, 165f, -165f };        // where each arm of the Kraken points

        private static void Pose(float dt)
        {
            float t = act >= 0 ? Time.time - actAt : 0f, w = Mathf.Repeat(Time.time * 6.283f, 6283f), pitch = 0f, roll = 0f, lift = 0f;
            stride += moved * dt * (kind == Widow ? 0.8f : 0.3f);
            float s = Mathf.Sin(stride), walking = Mathf.Clamp01(moved / 4f);
            if (kind == Kraken)                          // eight arms that sway, each with a joint in the middle
            {
                const string upper = "1234uvfg", lower = "ABCDEFGN";
                for (int i = 0; i < 8; i++)
                {
                    float bend = 9f * Mathf.Sin(w * 0.35f + i * 1.3f), curl = 14f * Mathf.Sin(w * 0.35f + i * 1.3f - 0.9f), side = 8f * Mathf.Sin(w * 0.22f + i * 2f);
                    if (act == A1 && i < (raged ? 3 : 2))
                    {
                        float q = t - i * 0.35f, up = q < 1.15f ? Sm(q) : 0f, down = q < 2.2f ? Mathf.Clamp01((q - 1.15f) / 0.15f) : 0f;
                        bend = -38f * up + 62f * down; curl = -20f * up + 48f * down; side = 0f;
                    }
                    if (act == A4) { float k = t < 1.9f ? Sm(t / 0.8f) : 0f; bend = Mathf.Lerp(bend, 58f, k); curl = Mathf.Lerp(curl, 30f, k); }
                    if (act == Arrive || act == A5) { bend -= 14f; curl -= 20f; }
                    if (act == A6) { float k = t < 2.1f ? Sm(t / 0.6f) : 0f; bend = Mathf.Lerp(bend, -26f, k); curl = Mathf.Lerp(curl, -34f, k); }
                    if (act == HurtAct) { bend += 22f * Mathf.Sin(t * 14f + i); curl += 26f * Mathf.Sin(t * 11f + i); }
                    float a = ArmTurn[i] * Mathf.Deg2Rad;
                    var axis = new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a));
                    if (part.TryGetValue(upper[i], out var arm) && arm != null) arm.localRotation = Quaternion.Euler(0f, side, 0f) * Quaternion.AngleAxis(bend, axis);
                    if (part.TryGetValue(lower[i], out var end) && end != null) end.localRotation = Quaternion.AngleAxis(curl, axis);
                }
                if (act == A4 && t > 0.9f && t < 1.8f) facing += 520f * dt;
                pitch = act == A2 ? -12f * Sm(t / 0.5f) : act == Roar ? -14f : 3f * Mathf.Sin(w * 0.2f);
                roll = act == HurtAct ? 9f * Mathf.Sin(t * 9f) : 0f;
            }
            else if (Like == Monkey)                     // shoulders and elbows, hips and knees
            {
                float sl = s * 26f * walking, sr = -sl, el = -8f - 14f * Mathf.Max(s, 0f) * walking, er = -8f - 14f * Mathf.Max(-s, 0f) * walking, zl = 0f, zr = 0f;
                float hl = -sl * 0.8f, hr = -sr * 0.8f, kl = 20f * Mathf.Max(-s, 0f) * walking, kr = 20f * Mathf.Max(s, 0f) * walking, nod = Mathf.Sin(w * 0.25f) * 4f, tail = Mathf.Sin(w * 0.5f) * 18f;
                bool air = shown.y > gy + 2.5f;
                if (Own) OwnLimbs(t, w, ref sl, ref sr, ref el, ref er, ref zl, ref zr, ref hl, ref hr, ref kl, ref kr, ref pitch, ref roll, ref lift, ref nod);
                else if (act == Arrive && t < 4.4f)                      // he gallops in on all fours
                {
                    float g = Mathf.Sin(stride * 1.4f);
                    sl = sr = 42f * g; el = er = -18f - 22f * Mathf.Max(g, 0f); hl = hr = -46f * g; kl = kr = 12f + 44f * Mathf.Max(-g, 0f); pitch = 9f * g; lift = 0.12f * Mathf.Abs(g);
                }
                else if (act == A1)
                {
                    float up = t < 1.1f ? Sm(t / 0.9f) : 0f, down = Mathf.Clamp01((t - 1.1f) / 0.12f);
                    sl = sr = -165f * up + 16f * down; el = er = -28f * up; pitch = -24f * up + (t < 1.7f ? 14f * down : 0f); nod = -25f * up;
                }
                else if (act == A6)                      // bends down, tears it out, holds it up, throws
                {
                    float up = t < 2f ? Sm((t - 0.8f) / 0.4f) : 0f, thrown = t < 2.7f ? Mathf.Clamp01((t - 2f) / 0.15f) : 0f, bend = t < 0.9f ? Sm(t / 0.5f) : 0f;
                    sl = sr = -40f * bend - 168f * up - 55f * thrown; el = er = -30f * bend - 14f * up; pitch = 22f * bend - 12f * up + 16f * thrown; nod = -10f * up;
                }
                else if (act == A2)
                {
                    float go = Mathf.Repeat(Mathf.Max(t - 0.55f, 0f), 0.45f) / 0.45f, th = t < 0.55f || go >= 0.6f ? 0f : Sm(go * 2.2f);
                    sr = t < 0.55f ? -165f * Sm(t / 0.55f) : -165f + 120f * th; er = t < 0.55f ? -70f * Sm(t / 0.55f) : -70f + 62f * th; pitch = -8f; nod = -10f;
                }
                else if (act == Roar) { sl = sr = -38f; zl = 24f; zr = -24f; el = -105f + 32f * Mathf.Sin(w * 5f); er = -105f - 32f * Mathf.Sin(w * 5f); pitch = -16f; nod = -28f; }
                else if (act == A4)
                {
                    float k = t < 1.5f ? Sm((t - 0.3f) / 0.3f) : 0f;
                    zl = -72f * k; zr = 72f * k; sl = sr = -20f * k; tail = 60f;
                    if (t > 0.4f && t < 1.4f) facing += 720f * dt;
                }
                else if (act == A5 && t < 4.8f)          // hanging by one arm, the other one free
                {
                    bool right = t < 1f || (t >= 2.3f && t < 3.6f);
                    float swing = t < 3.6f ? Mathf.Sin(w * 0.75f) * 14f : Mathf.Sin(w * 1.2f) * 6f, th = 0f;
                    for (int i = 0; i < 3; i++) { float q = t - (3.8f + i * 0.35f); if (q > -0.25f && q < 0.3f) th = 1f - Mathf.Abs(q - 0.02f) * 3.5f; }
                    if (right) { sr = -176f; er = -4f; sl = -50f - 90f * th; el = -85f + 60f * th; zr = -6f; } else { sl = -176f; el = -4f; sr = -50f - 90f * th; er = -85f + 60f * th; zl = 6f; }
                    hl = 18f + swing; hr = 18f - swing; kl = 55f + swing; kr = 55f - swing; roll = (right ? -20f : 20f) + swing * 0.6f; nod = -15f; tail = swing * 3f; air = false;
                }
                else if (act == HurtAct) { pitch = 14f * Mathf.Sin(t * 9f) * (1f - t / 2f); roll = 10f * Mathf.Sin(t * 7f); sl = sr = -60f; el = er = -100f; nod = -30f; }
                if (air && !Own) { sl = sr = -150f; el = er = -30f; hl = hr = -70f; kl = kr = 95f; pitch = -15f; }
                Turn('l', sl, 0f, zl); Turn('u', el, 0f, 0f); Turn('r', sr, 0f, zr); Turn('v', er, 0f, 0f);
                Turn('2', hl, 0f, 0f); Turn('4', kl, 0f, 0f); Turn('1', hr, 0f, 0f); Turn('3', kr, 0f, 0f);
                Turn('t', 0f, tail, 0f); Turn('h', nod, Mathf.Sin(w * 0.13f) * 8f, 0f);
                lift += Mathf.Abs(s) * 0.06f * walking;
            }
            else if (Like == Roc)                        // each wing bends in the middle, and the tips follow a moment later
            {
                bool dive = act == A1 && t > 0.6f && t < 1.8f, down = act == HurtAct;
                float beat = act == A4 ? 2.4f : 0.9f, flap = Mathf.Sin(w * beat) * (act == A4 ? 40f : 28f), tip = Mathf.Sin(w * beat - 1.1f) * (act == A4 ? 34f : 24f) - 6f;
                if (dive) { flap = -8f; tip = -30f; }
                if (act == A6 && t > 1.4f && t < 4.8f) { flap = -26f + (t < 2f ? 40f * Mathf.Sin(w * 2f) : 3f * Mathf.Sin(w * 0.7f)); tip = 62f; }       // wings folded on its perch
                if (down) { flap = -22f + 5f * Mathf.Sin(w * 2f); tip = 48f + 8f * Mathf.Sin(w * 2.3f); }
                Turn('r', 0f, dive ? 38f : 0f, flap); Turn('l', 0f, dive ? -38f : 0f, -flap);
                Turn('v', 0f, dive ? 30f : 0f, tip); Turn('u', 0f, dive ? -30f : 0f, -tip);
                Turn('t', Mathf.Sin(w * 0.9f) * 8f + (dive ? -10f : 0f), 0f, 0f); Turn('h', act == A6 && t > 1.6f && t < 2.2f ? -25f : act == A2 || act == A3 || act == A6 ? 28f : dive ? 12f : Mathf.Sin(w * 0.3f) * 6f, Mathf.Sin(w * 0.2f) * 10f, 0f);
                Turn('1', dive ? -75f : down ? 0f : 40f, 0f, 0f); Turn('2', dive ? -75f : down ? 0f : 40f, 0f, 0f);
                pitch = act == A1 ? (dive ? 38f : t >= 1.8f ? -28f : 0f) : act == A4 ? -32f : 0f;
                roll = act < 0 || act == A2 || act == A3 ? -16f : 0f;
                lift = down ? 0.9f : 0f;
            }
            else if (kind == Widow)                      // eight legs, each with a knee
            {
                const string upper = "1234uvfg", lower = "ABCDEFGN";
                for (int i = 0; i < 8; i++)
                {
                    float ph = (i % 2 == i / 2 % 2 ? s : -s) * walking, side = i % 2 == 1 ? -1f : 1f, up = Mathf.Max(ph, 0f) * 16f, y = ph * 14f * side, z = side * up, knee = -side * up * 0.7f;
                    if (act == A3 && i < 2)
                    {
                        float rise = t < 1f ? Sm(t / 0.8f) : 0f, strike = t < 2.2f ? Mathf.Clamp01((t - 1f) / 0.1f) : 0f;
                        z = side * (48f * rise - 14f * strike); knee = side * (-55f * rise + 62f * strike);
                    }
                    if ((act == A2 || act == A6 && (t < 1.4f || t > 4f)) && shown.y > gy + 1.5f) { z = side * -24f; knee = side * 40f; }
                    if (act == Arrive && t < 3.5f) { z = side * (-18f + 6f * Mathf.Sin(w * 2f + i)); knee = side * 34f; }
                    if (act == HurtAct) { z = side * 10f * Mathf.Sin(t * 12f + i); knee = side * 14f * Mathf.Sin(t * 9f + i); }
                    Turn(upper[i], 0f, y, z); Turn(lower[i], 0f, 0f, knee);
                }
                Turn('t', act == A4 ? (t < 2.4f ? -24f * Sm(t / 0.6f) : 0f) : Mathf.Sin(w * 0.6f) * 4f, 0f, 0f);
                Turn('h', act == A1 ? -26f : Mathf.Sin(w * 0.8f) * 6f, 0f, 0f);
                Turn('l', Mathf.Sin(w * 3f) * 12f, 0f, 0f); Turn('r', -Mathf.Sin(w * 3f) * 12f, 0f, 0f);
                lift = act == A3 ? (t < 1f ? 0.5f * Sm(t / 0.8f) : 0f) : Mathf.Sin(w * 0.6f) * 0.1f;
                pitch = act == A1 || act == A4 ? -14f * Mathf.Clamp01(t / 0.5f) : act == A3 ? -10f : 0f;
            }
            else                                         // the wyrm's four jaws
            {
                float open = 10f + 6f * Mathf.Sin(w * 0.7f);
                if ((act == Arrive || act == A1 || act == A6) && t > 1f && t < 2.8f) open = 46f;
                if (act == A2 && t > 0.8f && t < 2.3f) open = 30f + 16f * Mathf.Sin(w * 2.4f);
                if (act == HurtAct) open = 28f + 10f * Mathf.Sin(t * 10f);
                Turn('r', 0f, open, 0f); Turn('l', 0f, -open, 0f); Turn('1', -open, 0f, 0f); Turn('2', open, 0f, 0f);
            }
            if (dying > 0f)
            {
                float k = kind == Jack ? 0f : Mathf.Clamp01((Time.time - dying) / 3.5f);      // he lies already
                if (kind != Wyrm) roll += 80f * k;
                lift -= K.Wide * 0.17f * k * k;
                pitch += 20f * k;
            }
            if (root == null) return;
            if (kind == Wyrm)
            {
                Vector3 way = trail.Count > 1 ? trail[0] - trail[1] : Ahead(facing);
                root.transform.SetPositionAndRotation(shown, way.sqrMagnitude > 0.0025f ? Look(way) : Quaternion.Euler(0f, facing, 0f));
                for (int i = 0; i < Segs; i++)           // each part of its body follows the way its head went, thinner towards the tail
                {
                    string model = SegWants(i);
                    if (seg[i] == null || segModel[i] != model)
                    {
                        if (seg[i] != null && segModel[i] == "wyrmarm") Burst("brock", seg[i].transform.position, 8, 10f, 0.6f);
                        Away(seg[i]);
                        seg[i] = Thing(model);
                        segModel[i] = model;
                        if (seg[i] != null)
                        {
                            seg[i].transform.localScale = Vector3.one * (K.Scale * (1f - 0.03f * (i + 1)));
                            if (hits.TryGetValue(model == "wyrmtail" ? "wyrmtail" : "wyrmseg", out var ring)) foreach (var h in ring) Frost.Capsule(seg[i].transform, h.A, h.B, h.R);
                        }
                    }
                    if (seg[i] == null) continue;
                    float wantD = (i + 1) * 5.2f * (1f - 0.014f * i), d = 0f;
                    Vector3 p = shown, q = shown;
                    for (int j = 0; j + 1 < trail.Count; j++)
                    {
                        float step = Vector3.Distance(trail[j], trail[j + 1]);
                        if (d + step >= wantD) { p = Vector3.Lerp(trail[j], trail[j + 1], (wantD - d) / Mathf.Max(0.001f, step)); q = trail[j]; break; }
                        d += step;
                        p = trail[j + 1];
                        q = trail[j];
                    }
                    seg[i].transform.SetPositionAndRotation(Up(p, dying > 0f ? lift * K.Scale : 0f), (q - p).sqrMagnitude > 0.0025f ? Look(q - p) : Quaternion.Euler(0f, facing, 0f));
                }
                return;
            }
            root.transform.SetPositionAndRotation(Up(shown, lift * K.Scale), Quaternion.Euler(pitch, facing, roll));
        }

        // ---- hurting it ----

        private static void Hurt(int spot, int amount, bool blade = false)
        {
            var p = SpotAt(spot);
            Burst("bspark", p, 4, 6f, 0.8f);
            if (!blade) Plugin.Show((spot == Core ? "Weak spot hit! " : K.Hit + " ") + amount);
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
                float d = Vector3.Distance(p, SpotAt(i)) - Spots[i].Reach;
                if (d < reach) { reach = d; best = i; }
            }
            return best;
        }

        /// <summary>The weak spot that can be hit now and is closest to where I point. For the boomerang.</summary>
        internal static bool Aim(Vector3 start, Vector3 dir, float far, out Vector3 found)
        {
            found = Vector3.zero;
            if (!Alive) return false;
            if (Own) return OwnAim(start, dir, far, out found);
            bool open = GuardsLeft == 0, any = false;
            float least = 0.8f;
            for (int i = 0; i <= Core; i++)
            {
                if (health[i] <= 0 || (i == Core) != open) continue;
                Vector3 p = SpotAt(i), way = p - start;
                if (way.magnitude > far || Vector3.Dot(way.normalized, dir) < least) continue;
                least = Vector3.Dot(way.normalized, dir);
                found = p;
                any = true;
            }
            return any;
        }

        /// <summary>My boomerang or thunder spear came by here.</summary>
        internal static void Thrown(Vector3 p, float reach, int amount)
        {
            if (!Alive || Time.time < nextThrown) return;
            if (Own) { if (OwnHit(p, reach, amount)) nextThrown = Time.time + 0.4f; return; }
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
                if (!Cuts.Edge(pm, h, out var edge)) continue;
                int force = Cuts.Force(h);
                if (Own)                                     // these have their own parts: what a blade does there, and how often
                {
                    if (force < 1 || Time.time < nextCut[h]) continue;
                    foreach (var p in edge) if (OwnHit(p, 0.45f, force)) { nextCut[h] = Time.time + 0.5f; Cuts.Done(pm, h, force, Cuts.Armour); break; }
                    continue;
                }
                int spot = -1;
                foreach (var p in edge) if (spot < 0) spot = SpotNear(p, 0.45f);
                if (spot < 0 || !Cuts.In(Cuts.Who.Beast, h)) continue;
                Cuts.Done(pm, h, force, spot == Core ? Cuts.Weak : Cuts.Armour);
                Hurt(spot, force, true);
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
                if (kind == Jack && root != null) JackDying();
                if (bar != null) bar.transform.localScale = Vector3.one * 0.001f;
                return;
            }
            if (!on) return;
            float wide = kind >= 0 && kind < Widths.Length ? Widths[kind] : 0f;      // trees and houses of the better Titan Forest are in their way too
            if (Games.Host)
            {
                var was = pos;
                Lead(dt);
                if (wide > 0f && Forest.Whole) pos = Forest.Around(pos, act >= 0 ? aim : target >= 0 && Games.HeadOf(target, out var hunted) ? hunted : home, wide, Mathf.Min(Vector3.Distance(was, pos), 1f));
            }
            else if (Time.time - heard > 12f) { Remove(); return; }
            if (root == null && !BuildIt()) return;
            Vector3 before = shown;
            if (kind == Samurai && Vector3.Distance(shown, pos) > 5f && (act == A3 || act == A5)) facing = yaw;      // he stands somewhere else all at once
            shown = Vector3.Distance(shown, pos) > (kind == Kraken ? 8f : kind == Samurai && (act == A3 || act == A5) ? 5f : 60f) ? pos : Vector3.Lerp(shown, pos, 1f - Mathf.Exp(-10f * dt));
            float since = act >= 0 ? Time.time - actAt : 0f;         // while it whirls around, nothing turns it back
            bool whirls = kind == Monkey ? act == A4 && since > 0.4f && since < 1.4f : kind == Kraken ? act == A4 && since > 0.9f && since < 1.8f : kind == Jack && act == JSpin && since > 0.8f && since < 3.7f;
            if (!whirls)                                         // like a normal titan, so you can get to its side and its back
            {
                bool free = act == Arrive || kind == Wyrm || kind == Jack && (act == JFelled || act == JBurn) || Like == Roc && act >= 0;      // these don't turn after you
                float most = free ? 400f : Titans.BossTurn(Frost.HardOf(Beasts.Now + 2));
                facing += Mathf.Clamp(Mathf.DeltaAngle(facing, yaw) * (1f - Mathf.Exp(-8f * dt)), -most * dt, most * dt);
            }
            moved = Mathf.Lerp(moved, Vector3.Distance(shown, before) / Mathf.Max(dt, 0.001f), 6f * dt);
            if (moved > 12f && wide > 0f && Time.time > nextCrash && Forest.Whole && Forest.Touches(shown, wide + 0.8f))      // it runs into something: bark and stones fly
            {
                nextCrash = Time.time + 1.3f;
                var hit = shown + Quaternion.Euler(0f, facing, 0f) * Vector3.forward * wide;
                Air.Dust(hit, 13f);
                Burst("bleaf", hit + Vector3.up * 12f, 8, 9f, 1.2f);
                for (int i = 0; i < 4; i++) AddBit("brock", hit + Vector3.up * 3f, UnityEngine.Random.insideUnitSphere * 9f + Vector3.up * 6f, 1.8f, UnityEngine.Random.Range(0.4f, 1f), 0.04f, true);
                Sfx.Play("thud", hit, 1f, 60f, UnityEngine.Random.Range(0.7f, 0.9f));
            }
            if (!Games.Host && Time.time > nextGround) { nextGround = Time.time + 0.3f; gy = FloorAt(shown, Like == Roc || kind == Wyrm || kind == Kraken ? home.y : shown.y); }
            if (kind == Wyrm && (trail.Count == 0 || Vector3.Distance(trail[0], shown) > 0.6f)) { trail.Insert(0, shown); if (trail.Count > 200) trail.RemoveAt(trail.Count - 1); }
            if (Own) OwnTick();
            for (int i = 0; i < Core && !Own; i++)       // something was cut off
            {
                bool still = health[i] > 0;
                if (had[i] && !still) { if (kind != Wyrm && !Legs) Shatter(i); Sfx.Play("break", SpotAt(i), 1f, 20f, K.Pitch); Burst(kind == Roc ? "bfluff" : kind == Wyrm ? "brock" : "bspark", SpotAt(i), 8, 9f, 1f); }
                had[i] = still;
                if (kind != Wyrm && still != legShown[i]) { legShown[i] = still; if (part.TryGetValue(Legs ? Spots[i].G : "5678"[i], out var leg) && leg != null) leg.gameObject.SetActive(still); }
            }
            if (kind == Monkey && !groveMade && Time.time - born > 6.6f) Grove(Time.time, false);        // I came later: his trees stand already
            Pose(dt);
            Acting(head, have, dt);
            Extras();
            float all = 0f, left = 0f;
            for (int i = Own ? Core : 0; i < 5; i++) { left += health[i]; all += Most(i); }
            if (have) Frost.Left = left / Mathf.Max(all, 1f);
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
            if (what == "beastruin") { Ruins.Message(from, d); return true; }
            if (what == "beastrip" || what == "beastwb") { RipperMessage(from, what, d); return true; }
            if (what == "beastfall" || what == "beastjack") { JackMessage(from, what, d); return true; }
            if (what == "beastwhy")                      // another player says why the wall is not torn or the sky not changed on their device
            {
                if (d.Length > 1 && d[1] is string reason && reason.Length < 200)
                {
                    Safe.Log.LogWarning($"{Games.Name(from.ActorNumber)} does not see it all: {reason}");
                    if (Games.Host && !from.IsLocal) Plugin.Show($"{Games.Name(from.ActorNumber)} does not see it all: {reason}");
                }
                return true;
            }
            if (what == "beast")
            {
                if (!from.IsMasterClient || Games.Host || Time.time < quiet || d.Length < 12 || !(d[1] is int k) || !(d[2] is Vector3 p) || !(d[3] is float y) || !(d[4] is int[] hp) || !(d[5] is float s)
                    || !(d[6] is float age) || !(d[7] is int a) || !(d[8] is float actAge) || !(d[9] is Vector3 to) || !(d[10] is int q) || !(d[11] is Vector3 hm)) return true;
                if (k < 0 || k >= kinds.Length || hp.Length != 5 || !Ok(p) || !Ok(to) || !Ok(hm) || !Ok(y) || !Ok(s) || !Ok(age) || !Ok(actAge) || a < -1 || a >= Length[k].Length) return true;
                bool first = !on || k != kind || Vector3.Distance(hm, home) > 1f;       // another place: it was called again
                if (first)
                {
                    Away(root); Away(bar);
                    root = bar = null;
                    FellTrees();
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
            if (what == "beasthit") { if (Games.Host && d.Length > 2 && d[1] is int spot && d[2] is int amount && Link.Few(from, "beasthit", 4, 0.4f)) { if (Own) OwnHeard(spot, amount, from.ActorNumber); else Damage(spot, amount, from.ActorNumber); } }
            else if (what == "beastbar") { if (from.IsMasterClient && !Games.Host && d.Length > 1 && d[1] is int barrel) BarrelBack(barrel, 0); }
            else if (what == "beastdead") { if (from.IsMasterClient && on) Die(); }
            else if (what == "beastgone") { if (from.IsMasterClient) Remove(); }
            else if (what == "beastwin") { if (from.IsMasterClient && d.Length > 1 && d[1] is int won && won >= 0 && won < kinds.Length && Link.Ready(from, "beastwin" + won, 4f)) Progress.WonFrost(kinds[won].Stat, kinds[won].Name); }
            return true;
        }
    }
}
