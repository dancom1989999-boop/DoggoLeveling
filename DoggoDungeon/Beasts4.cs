// The Giant Lumberjack: only in the better Titan Forest, where he sleeps in the giant house.
// 1. The axe. He wakes up, takes it from the wall, walks out and fells a tree. Then he sees you. He throws his axe, and it comes back; he cuts
//    trees and throws them like spears. He is beaten the way he beats trees: cut the glowing notch in BOTH his boots, he sways; then put both
//    hooks into him and pull him over. On the ground his nape is open. Every fall costs him a sixth of his health.
// 2. The chainsaw, from half of his health on. Three cans of fuel hang on him. Cut them open and he is soaked; then hit his running saw: it
//    throws sparks, and he burns. Mostly that is the end of him.
// 3. Sometimes it is not: then he sets the forest on fire and takes the axe AND the saw. He burns too hot to be cut. Trees he has notched
//    glow: put both hooks into one and pull, and it falls on him. Three of them bury him.
// health[Core] is the bar. health[3] = the phase + 16 * the tree he is busy with. Phase 1: health[0], [1] = what is left of the notches (right, left).
// Phase 2: health[0..2] = the cans (left hip, right hip, back). Phase 3: health[0] = how many trees have hit him.
// The trees that are cut have the same numbers on every machine. The host says which one falls and to which side ("beastfall"), and now and then
// which ones are gone and which are notched ("beastjack"), for those who come later.
// The same as beasts4.inc of the Quest version.
using System.Collections.Generic;
using AoQShared;
using UnityEngine;
using BepInEx.Configuration;
using PunPlayer = Photon.Realtime.Player;
using static DoggoLeveling.Bits;

namespace DoggoLeveling
{
    internal static partial class Beasts
    {
        private const int JThrow = A1, JSpear = A2, JSpin = A3, JSplit = A4, JLogs = A5, JChop = A6, JRage = 9, JRush = 10, JKick = 11, JFrenzy = 12, JSpray = 13, JDrop = 14,
            JWobble = 15, JFelled = 16, JBurn = 17, JInferno = 18, JCross = 19, JWaves = 20, JRain = 21, JCrushed = 22;
        private const float JkFalls = 2.9f, JkCut = 0.42f, JkWakes = 15.5f;      // so long a tree takes to fall; the piece of a tree that he throws; so long he takes to come out

        internal static readonly string[] ThirdModes = { "By chance (1 of 5)", "Always", "Never" };
        private static ConfigEntry<string> third;
        internal static int Third { get => Mathf.Max(0, System.Array.IndexOf(ThirdModes, third.Value)); set => third.Value = ThirdModes[value]; }

        private sealed class Fell { internal int Tree, Landed; internal float Dir, High, Thick, T0; internal GameObject Go; internal Vector3 Foot; }
        private sealed class Roll { internal Vector3 At, Way; internal float T0, T1, Size, Turn; internal GameObject Go; }
        private struct Lying { internal GameObject Go; internal float Until; }
        private static readonly List<Fell> fells = new List<Fell>();
        private static readonly List<Roll> rolls = new List<Roll>();
        private static readonly List<Lying> lying = new List<Lying>();
        private static readonly int[] jkLean = { -1, -1, -1 };
        private static readonly GameObject[] jkBand = new GameObject[3];
        private static GameObject jkProp, jkAxe;
        private static int jkStep, jkGoal = -1, jkTree = -1, jkPuller, jkSlot = -1, jkPulling = -1;
        private static bool jkThird, jkChecked;
        private static float jkHigh, jkDir, jkGoalUntil, jkNextList, jkFallen, jkNextLean, jkStill, jkLoop, jkFireLoop, jkNextFlame, jkNextDrip, jkVoice, jkHeld, jkSaid, jkStrain;
        private static Vector3 jkFrom, jkWas;

        private static void JackInit() => third = Plugin.Cfg.Bind("Bosses", "LumberjackThirdPhase", ThirdModes[0], new ConfigDescription("Giant Lumberjack: does he get up again when he burns, and set the forest on fire. The host decides.", new AcceptableValueList<string>(ThirdModes)));

        private static int JkPhase => Mathf.Clamp(health[3] & 15, 1, 3);
        private static void JkSet(int phase, int tree) => health[3] = phase + 16 * (tree < 0 ? 4000 : tree);
        private static int JkNow { get { int t = health[3] >> 4; return Forest.TreeIs(t) ? t : -1; } }
        private static int JkPart => Most(Core) / 6;
        private static int JkNotch => Mathf.RoundToInt(900f * strength);
        private static int JkNeed => Frost.HardOf(Beasts.Now + 2) ? 4 : 3;
        private static int JkLeft(int n) { int c = 0; for (int i = 0; i < n; i++) if (health[i] > 0) c++; return c; }
        private static Vector3 JkPoint(char g, float x, float y, float z) => part.TryGetValue(g, out var tr) && tr != null ? tr.TransformPoint(new Vector3(x, y, z)) : Up(shown, 12f);
        private static Vector3 JkCan(int i) => JkPoint("ABC"[i], 0f, 0f, 0f);
        private static void Loud(string name, Vector3 at, float near, float pitch) => Sfx.Play(name, at, 1f, near, pitch);
        private static Color32 Rgba(uint c) => new Color32((byte)(c >> 24), (byte)(c >> 16), (byte)(c >> 8), (byte)c);
        private static Vector3 Ball => Random.insideUnitSphere;
        /// <summary>How far it is from this place to the line from a to b.</summary>
        private static float ToLine(Vector3 p, Vector3 a, Vector3 b) { Vector3 d = b - a; float l = d.sqrMagnitude; return Vector3.Distance(p, a + d * (l > 0f ? Mathf.Clamp01(Vector3.Dot(p - a, d) / l) : 0f)); }
        private static Quaternion LeanTo(float side, float deg) => Quaternion.Euler(0f, side, 0f) * Quaternion.Euler(deg, 0f, 0f) * Quaternion.Euler(0f, -side, 0f);
        private static void JkZone(string model, Vector3 p, float strikes, float lasts, float r, float h, Vector3 scale, string mark) { p.y = FloorAt(p, p.y); Hazard(Zone, model, p, p, Time.time, strikes, strikes + lasts, r, h, scale, mark, 0); }

        private static string JackStatus()
        {
            int p = (int)(health[Core] * 100L / Mathf.Max(1, Most(Core))), f = JkPhase;
            if (act == Arrive) return "Giant Lumberjack: he wakes up in his house. Get out of the way of the door!";
            if (act == JWobble) return "Giant Lumberjack: he sways! Put BOTH hooks into him and hold on: pull him over";
            if (act == JFelled) return "Giant Lumberjack: TIMBER! Cut his nape while he lies there";
            if (act == JBurn) return "Giant Lumberjack: he burns!";
            if (f == 1) return $"Giant Lumberjack: {p}% left. Cut the glowing notch in both his boots ({JkLeft(2)} left), then pull him over with both hooks";
            if (f == 3) return $"Giant Lumberjack: he burns too hot to be cut. Both hooks into a tree with a glowing ring, and pull it down on him: {health[0]} of {JkNeed}";
            return JkLeft(3) > 0 ? $"Giant Lumberjack: {p}% left. Cut open the red cans of fuel on his hips and his back: {JkLeft(3)} left" : "Giant Lumberjack: he is soaked in fuel! Hit his chainsaw: the sparks set him on fire";
        }

        private static void JackGone()
        {
            foreach (var f in fells) Away(f.Go);
            foreach (var r in rolls) Away(r.Go);
            foreach (var l in lying) Away(l.Go);
            fells.Clear(); rolls.Clear(); lying.Clear();
            for (int i = 0; i < 3; i++) { Away(jkBand[i]); jkBand[i] = null; jkLean[i] = -1; }
            Away(jkProp); Away(jkAxe);
            jkProp = jkAxe = null;
            jkPulling = -1; jkHeld = 0f;
            if (!Forest.Here) return;
            Forest.TreesBack();
            Forest.ShakeTrees(shown, 0f);
            Sky.Burn(0f);
        }

        private static void JackStart()
        {
            if (kind != Jack) return;
            JackGone();
            jkStep = 0; jkThird = jkChecked = false; jkGoal = jkTree = jkSlot = -1; jkPuller = Me;
            jkNextList = jkNextLean = jkStill = 0f;
            raged = true;
            health[0] = health[1] = JkNotch; health[2] = 1;
            JkSet(1, -1);
        }

        /// <summary>A place in his house, seen from its middle. z is towards the door.</summary>
        private static Vector3 JkHouse(float x, float z) { Forest.Giant(out _, out float y); return home + Quaternion.Euler(0f, y, 0f) * new Vector3(x, 0f, z); }

        private static readonly float[] wakeAt = { 0f, 5.6f, 8f, 9.8f, 11.6f, 13.6f, JkWakes }, wakeX = { 9f, 9f, -16f, -16f, 0f, 0f, 2f }, wakeZ = { 11f, 11f, 13f, 13f, 14f, 44f, 72f };

        /// <summary>Where he is while he wakes up.</summary>
        private static void JkWake(float t, out Vector3 p, out float turn)
        {
            Forest.Giant(out _, out float y);
            int i = 0;
            while (i < 5 && t > wakeAt[i + 1]) i++;
            float k = Mathf.Clamp01((t - wakeAt[i]) / (wakeAt[i + 1] - wakeAt[i]));
            Vector3 a = JkHouse(wakeX[i], wakeZ[i]), b = JkHouse(wakeX[i + 1], wakeZ[i + 1]), d = b - a;
            p = Vector3.Lerp(a, b, k);
            p.y = home.y + 1.95f * (1f - Mathf.Clamp01((Mathf.Lerp(wakeZ[i], wakeZ[i + 1], k) - 26f) / 9f));      // the floor of the house is higher than the ground
            turn = t < 5.6f ? y : t > 8f && t < 9.8f ? y - 90f : d.magnitude > 1f ? YawOf(d) : y;
        }

        // ---- trees that fall ----

        private static void JkFell(int tree, float dir)
        {
            if (!Forest.TreeStands(tree)) return;
            if (fells.Count < 10)
            {
                var foot = Forest.Tree(tree, out float thick, out float high);
                fells.Add(new Fell { Tree = tree, Dir = dir, Thick = thick, High = high, Foot = foot, T0 = Time.time, Go = Forest.TreeLook(tree) });
                Loud("treecrack", Up(foot, 4f), 90f, Random.Range(0.85f, 1.05f));
                Air.Dust(foot, 9f);
            }
            Forest.TreeFell(tree, true);
            for (int i = 0; i < 3; i++) if (jkLean[i] == tree) { jkLean[i] = -1; Away(jkBand[i]); jkBand[i] = null; }
        }

        private static void JkSayFall(int tree, float dir, int pulled) { if (!Games.Host || !Forest.TreeStands(tree)) return; Link.SendOwn("beastfall", tree, dir, pulled); JkFell(tree, dir); }

        private static void JkFellsTick(Vector3 head, bool have)
        {
            float now = Time.time;
            for (int i = fells.Count - 1; i >= 0; i--)
            {
                var f = fells[i];
                float t = now - f.T0, k = Mathf.Clamp01(t / JkFalls), deg = 88f * Mathf.Pow(k, 2.7f);
                if (t > JkFalls) deg = 88f - 3.5f * Mathf.Abs(Mathf.Sin((t - JkFalls) * 7f)) * Mathf.Max(0f, 1f - (t - JkFalls) * 1.4f);
                Vector3 way = Ahead(f.Dir), top = f.Foot + way * (Mathf.Sin(deg * Mathf.Deg2Rad) * f.High) + Vector3.up * (Mathf.Cos(deg * Mathf.Deg2Rad) * f.High);
                float sink = t > 11f ? (t - 11f) * 3f : 0f;
                if (f.Go != null) f.Go.transform.SetPositionAndRotation(Up(f.Foot, f.Thick * 0.7f * k - sink), LeanTo(f.Dir, deg) * Quaternion.Euler(0f, Forest.TreeYaw(f.Tree), 0f));
                if (have && t < JkFalls + 0.15f && deg > 16f && ToLine(head, f.Foot, top) < f.Thick + 2.6f) HurtMe(0, f.Foot);
                if (f.Landed == 0 && t > 0.9f) { f.Landed = 1; Loud("treerush", Vector3.Lerp(f.Foot, top, 0.6f), 120f, Random.Range(0.85f, 1f)); }
                if (f.Landed == 1 && t > JkFalls - 0.06f)
                {
                    f.Landed = 2;
                    Vector3 end = f.Foot + way * f.High;
                    Loud("treecrash", Vector3.Lerp(f.Foot, end, 0.45f), 220f, Random.Range(0.82f, 1f));
                    ShakeHands(have ? 0.3f + 0.7f * Mathf.Clamp01(1f - ToLine(head, f.Foot, end) / 200f) : 0.3f, 0.5f);
                    for (int q = 1; q < 8; q++) Air.Dust(Up(Vector3.Lerp(f.Foot, end, q / 7f), 1f), q == 3 || q == 6 ? 19f : 12f);
                    Burst("brock", Vector3.Lerp(f.Foot, end, 0.4f), 8, 14f, 1.2f);
                    Burst("bleaf", Up(Vector3.Lerp(f.Foot, end, 0.85f), 4f), 14, 16f, 1.6f);
                }
                if (t > 14f) { Away(f.Go); fells.RemoveAt(i); }
            }
        }

        // ---- things he throws ----

        /// <summary>The cut piece of the tree he holds or throws: pointed at this side, held at this place.</summary>
        private static void JkHoldTree(int tree, Vector3 at, Vector3 dir, float spin)
        {
            float h = 90f;
            if (jkProp == null) { jkProp = Forest.TreeLook(tree); if (jkProp != null) jkProp.transform.localScale = Vector3.one * JkCut; }
            if (tree >= 0) Forest.Tree(tree, out _, out h);
            dir = dir.sqrMagnitude > 1e-8f ? dir.normalized : Vector3.forward;
            if (jkProp != null) jkProp.transform.SetPositionAndRotation(at + dir * (h * JkCut * 0.3f), Look(dir) * Quaternion.Euler(-90f, 0f, 0f) * Quaternion.Euler(0f, spin, 0f));
        }

        /// <summary>It stays where it hit for a while.</summary>
        private static void JkLeaveTree(float seconds)
        {
            if (jkProp == null) return;
            if (lying.Count >= 6) { Away(lying[0].Go); lying.RemoveAt(0); }
            lying.Add(new Lying { Go = jkProp, Until = Time.time + seconds });
            jkProp = null;
        }

        private static void JkImpact(Vector3 p, float size, string name)
        {
            Loud(name, p, 200f, Random.Range(0.8f, 0.95f));
            Air.Dust(p, size);
            for (int i = 0; i < 5; i++) Air.Dust(p + Ahead(i * 72f) * (size * 0.7f), size * 0.5f);
            Burst("brock", Up(p, 1f), 12, 20f, 1.6f);
            Burst("lump", Up(p, 1f), 5, 15f, 1.1f);
            if (MyHead(out var me)) ShakeHands(0.2f + 0.8f * Mathf.Clamp01(1f - Vector3.Distance(me, p) / 180f), 0.4f);
        }

        private static void JkRing(Vector3 p, float speed, float lasts, float high)
        {
            Hazard(Ring, null, p, p, Time.time, Time.time, Time.time + lasts, speed, high, Vector3.one, null, 0);
            for (int i = 0; i < 16; i++) AddBit("bdust", Up(p, 1f), Ahead(i * 22.5f) * speed, lasts, 4f, 6f, false);
        }

        private static void JkRollsTick(Vector3 head, bool have, float dt)
        {
            float now = Time.time;
            for (int i = rolls.Count - 1; i >= 0; i--)
            {
                var r = rolls[i];
                if (now < r.T0) continue;
                if (now > r.T1) { Air.Dust(r.At, 9f); Burst("brock", r.At, 4, 9f, 0.7f); Away(r.Go); rolls.RemoveAt(i); continue; }
                if (r.Go == null) { r.Go = Thing("jlog"); if (r.Go != null) r.Go.transform.localScale = new Vector3(r.Size * 2f, r.Size * 2f, r.Size * 2.6f); }
                float t = now - r.T0, hop = Mathf.Abs(Mathf.Sin(t * 5f + r.Turn)) * 1.1f * Mathf.Clamp01(1.5f - t * 0.3f);
                r.At += r.Way * dt;
                Vector3 at = Up(r.At, r.Size + hop), side = Vector3.Cross(Vector3.up, r.Way).normalized, end = side * (r.Size * 2.6f);
                if (r.Go != null) r.Go.transform.SetPositionAndRotation(at, Look(side) * Quaternion.Euler(0f, 0f, -t * r.Way.magnitude / r.Size * Mathf.Rad2Deg));
                if (have && ToLine(head, at - end, at + end) < r.Size + 1.3f) HurtMe(0, at);
                if (Random.Range(0, 7) == 0) Air.Dust(r.At, 4.5f);
            }
        }

        // ---- cutting him ----

        private static bool JackHit(Vector3 p, float reach, int amount)
        {
            float t = act >= 0 ? Time.time - actAt : 0f;
            int f = JkPhase;
            bool body = Flat(p, shown) < K.Wide + 2f + reach && p.y < shown.y + K.Top;
            if (act == JFelled && t > 1.4f && t < 7.4f && Vector3.Distance(p, SpotAt(4)) < Spots[4].Reach + 2.5f + reach)
            {
                HitShows("Nape hit!", p, amount);
                SayHit(Core, amount);
                return true;
            }
            if (f == 1 && act != Arrive && act != JFelled)
            {
                for (int i = 0; i < 2; i++)
                {
                    if (health[i] <= 0 || Vector3.Distance(p, SpotAt(i)) > Spots[i].Reach + 1f + reach) continue;
                    HitShows("Notch hit!", p, amount);
                    Sfx.Play("chop", p, 0.8f, 20f, 1.5f);
                    SayHit(i, amount);
                    return true;
                }
                if (body) Word(act == JWobble ? "He sways! Put BOTH hooks into him and hold on" : "You only tickle him. Cut the glowing notch in both his boots");
                return false;
            }
            if (f == 2 && act != JRage && act != JBurn)
            {
                for (int i = 0; i < 3; i++)
                {
                    if (health[i] <= 0 || Vector3.Distance(p, JkCan(i)) > (i == 2 ? 4.4f : 3.6f) + reach) continue;
                    HitShows("Fuel can hit!", p, amount);
                    SayHit(i, amount);
                    return true;
                }
                if (JkLeft(3) > 0) { if (body) Word("Your blade does not stop him. Cut open his red cans of fuel: both hips and his back"); return false; }
                if (ToLine(p, JkPoint('s', 0f, 0f, 0.1f), JkPoint('s', 0f, -0.04f, 1.5f)) < 3.2f + reach) { Sfx.Play("sparks", p, 1f, 40f, 1f); Burst("bspark", p, 20, 16f, 1.6f); SayHit(200, amount); return true; }
                if (body) Word("He is soaked in fuel. Hit his chainsaw: its sparks set him on fire");
                return false;
            }
            if (f == 3 && body) Word("He burns too hot! Pull a tree with a glowing ring down on him, with both hooks");
            return false;
        }

        private static void JackAim(List<Vector3> list)
        {
            int f = JkPhase;
            if (f == 1) { if (act == JFelled) list.Add(SpotAt(4)); else for (int i = 0; i < 2; i++) if (health[i] > 0) list.Add(SpotAt(i)); }
            if (f != 2) return;
            for (int i = 0; i < 3; i++) if (health[i] > 0) list.Add(JkCan(i));
            if (list.Count == 0) list.Add(JkPoint('s', 0f, 0f, 0.7f));
        }

        private static void JackWin(int by) { health[Core] = 1; Damage(Core, 1, by); }

        private static void JackHeard(int what, int amount, int by)
        {
            float now = Time.time;
            int f = JkPhase;
            if (what == Core && act == JFelled)                // at half of it the next part of the fight begins
            {
                int least = Most(Core) / 2;
                Damage(Core, health[Core] - amount < least ? Mathf.Max(health[Core] - least, 1) : amount, by);
                return;
            }
            if (f == 1 && (what == 0 || what == 1) && health[what] > 0 && act != Arrive && act != JFelled)
            {
                health[what] = Mathf.Max(0, health[what] - amount);
                SendState(true);
                if (health[what] > 0) return;
                if (JkLeft(2) > 0) { Link.Announce($"{Games.Name(by)} cut through one boot! Now the other one"); return; }
                Link.Announce("He sways like a tree! Put BOTH hooks into him and hold on: pull him over");
                Begin(JWobble, pos);
                nextAttack = now + Length[kind][JWobble] + 0.5f;
                return;
            }
            if (what == 300 && act == JWobble)                 // pulled over: he falls towards whoever did it
            {
                Vector3 to = pos + Ahead(yaw);
                if (by == Me) { if (MyHead(out var mine)) to = mine; } else if (Games.HeadOf(by, out var seen)) to = seen;
                jkPuller = by;
                Link.Announce($"TIMBER! {Games.Name(by)} pulls him over! Cut his nape");
                Begin(JFelled, to);
                yaw = YawOf(to - pos);
                nextAttack = now + Length[kind][JFelled] + 0.5f;
                return;
            }
            if (f == 2 && what >= 0 && what < 3 && health[what] > 0 && act != JRage && act != JBurn)
            {
                int take = Mathf.Min(amount, health[what]);
                health[what] -= take;
                if (health[Core] > take + 1) Damage(Core, take, by); else health[Core] = 1;
                SendState(true);
                if (health[what] > 0) return;
                int n = JkLeft(3);
                if (n == 0) { health[Core] = 1; SendState(true); }
                Link.Announce(n > 0 ? $"{Games.Name(by)} cut a can open! The fuel runs down on him. {n} left" : "He is soaked in fuel! Hit his CHAINSAW: the sparks set him on fire");
                return;
            }
            if (f == 2 && what == 200 && JkLeft(3) == 0 && act != JBurn && act != JRage)
            {
                Link.Announce($"{Games.Name(by)} strikes sparks from his saw. HE IS ON FIRE!");
                jkPuller = by;
                Begin(JBurn, pos);
                return;
            }
            if (f != 3 || what < 500 || what > 502 || jkLean[what - 500] < 0 || act == JInferno) return;
            int tree = jkLean[what - 500];
            jkPuller = by;
            jkSlot = what - 500;
            jkFrom = Forest.Tree(tree, out _, out jkHigh);
            jkChecked = false;
            jkDir = YawOf(pos - jkFrom);
            jkStill = now + JkFalls + 0.3f;                    // he looks up and forgets to run
            if (act >= 0 && act != JCrushed) { act = -1; SendState(true); }
            nextAttack = now + JkFalls + 1.2f;
            JkSayFall(tree, jkDir, 1);
            jkFallen = now + JkFalls;
        }

        // ---- host: what he does ----

        private static void JkSendList()
        {
            var l = new List<int> { jkLean[0], jkLean[1], jkLean[2] };
            Forest.TreesFelled(l, 153);
            jkNextList = Time.time + 4f;
            Link.SendOwn(new object[] { "beastjack", l.ToArray() });
        }

        /// <summary>He goes to a tree first, and does this when he is there. False = there is no tree around.</summary>
        private static bool JkToTree(int what)
        {
            jkTree = Forest.TreeNear(pos, 0f, 170f);
            if (jkTree < 0) return false;
            jkGoal = what;
            jkGoalUntil = Time.time + 15f;
            return true;
        }

        private static int JackLead(float dt, Vector3 T, bool has, float d, float speed, ref Vector3 goal)
        {
            float now = Time.time, t = now - actAt, r = Random.value;
            int a = act, f = JkPhase, tree = JkNow;
            Vector3 was = pos;
            goal = T;
            if (now > jkNextList) JkSendList();
            if (f == 3 && jkSlot >= 0 && !jkChecked && now > jkFallen)          // the tree is down: was he under it?
            {
                jkChecked = true;
                jkSlot = -1;
                if (ToLine(Low(pos, jkFrom.y), jkFrom, jkFrom + Ahead(jkDir) * jkHigh) < 13f)
                {
                    health[0]++;
                    bool last = health[0] >= JkNeed;
                    health[Core] = last ? 1 : (int)(Most(Core) * (float)(JkNeed - health[0]) / JkNeed);
                    Link.Announce(last ? $"{Games.Name(jkPuller)} buries him under a burning tree!" : $"TIMBER! {Games.Name(jkPuller)} drops a tree on him. {health[0]} of {JkNeed}");
                    nextAttack = now + Length[kind][JCrushed] + 0.5f;
                    goal = pos;
                    return JCrushed;
                }
                Link.Announce("Missed! Wait until he is closer to the tree");
            }
            if (f == 3 && a != JInferno && now > jkNextLean)                    // he notches trees around him
            {
                jkNextLean = now + 1.5f;
                for (int i = 0; i < 3; i++)
                {
                    if (jkLean[i] >= 0 && Forest.TreeStands(jkLean[i]) && Flat(Forest.Tree(jkLean[i]), pos) < 120f) continue;
                    jkLean[i] = -1;
                    for (int k = 0; k < 16 && jkLean[i] < 0; k++)
                    {
                        int q = Forest.TreeAny(pos, 100f);
                        if (q >= 0 && q != jkLean[0] && q != jkLean[1] && q != jkLean[2] && Flat(Forest.Tree(q), pos) > 12f) jkLean[i] = q;
                    }
                    JkSendList();
                }
            }
            if (a == Arrive) { JkWake(t, out pos, out yaw); gy = home.y; return -1; }
            if (a == JDrop)
            {
                float k = Mathf.Clamp01((t - 0.9f) / 1.25f);
                pos = Vector3.Lerp(from, aim, Sm(k));
                pos.y = Mathf.Lerp(from.y, aim.y, k) + Mathf.Sin(k * Mathf.PI) * 40f;
                if (Flat(aim, from) > 1f) yaw = YawOf(aim - from);
                return -1;
            }
            pos.y = gy;
            if (a == JRush)
            {
                float k = Mathf.Clamp01((t - 1.1f) / 2.3f);
                Vector3 way = FlatWay(from, aim), wanted = from + way * (Mathf.Clamp(Flat(aim, from) + 40f, 60f, 130f) * k);
                for (int n = 0; k > 0f && k < 1f && n < 3; n++)      // what stands in his way falls, to one side or the other
                {
                    int i = Forest.TreeNear(pos + way * 7f, 0f, 15f);
                    if (i < 0) break;
                    JkSayFall(i, YawOf(way) + (Random.Range(0, 2) == 0 ? 80f : -80f) + Random.Range(-15f, 15f), 0);
                }
                pos = Low(wanted, gy);
                yaw = YawOf(way);
                pos = Forest.Around(pos, pos + way, 5f, 1f);
                return -1;
            }
            if (a == JBurn)                                    // he runs in a circle, and then he falls
            {
                if (t > 1f && t < 6f) { yaw += 130f * dt; pos = Forest.Around(pos + Ahead(yaw) * (19f * dt), home, 5f, 19f * dt); }
                return -1;
            }
            if (a == JFelled)
            {
                yaw = YawOf(aim - pos);
                if (Cue(20, 1.5f)) { int least = Most(Core) / 2; Damage(Core, health[Core] - JkPart < least ? health[Core] - least + (health[Core] <= least ? 1 : 0) : JkPart, jkPuller); }
                return -1;
            }
            if (a == JChop)
            {
                yaw = YawOf(aim - pos);
                if (Cue(21, 3.7f)) JkSayFall(tree, has && d < 130f ? YawOf(T - aim) : YawOf(aim - pos), 0);
                return -1;
            }
            if (a == JSpear || a == JKick || a == JLogs)       // first towards the tree, then towards you
            {
                yaw = t < 1.3f && tree >= 0 ? YawOf(Forest.Tree(tree) - pos) : YawOf(aim - pos);
                return -1;
            }
            if (a == JSpin || a == JFrenzy || a == JCross)     // he comes after you while he swings
            {
                if (has && t > 0.8f && d > 7f && t < Length[kind][a] - 0.8f) WalkTo(T, (a == JSpin ? 11f : a == JCross ? 9f : 12f) * speed, dt);
                pos = Forest.Around(pos, T, 5f, Vector3.Distance(was, pos));
                return -1;
            }
            if (a >= 0) { if (a != Roar && a != JRage && a != JInferno && t < 0.7f && Flat(aim, pos) > 2f) yaw = YawOf(aim - pos); return -1; }
            if (f == 1 && JkLeft(2) == 0)                      // nobody pulled him over, or he is up again
            {
                if (lastAct == JFelled && health[Core] <= Most(Core) / 2 + 1)      // now he is really angry
                {
                    health[Core] = Most(Core) / 2;
                    health[0] = health[1] = health[2] = JkPart;
                    JkSet(2, -1);
                    Link.Announce("The Giant Lumberjack RAGES! The trees shake, and he takes his chainsaw. Cut open the red cans of fuel on him");
                    nextAttack = now + Length[kind][JRage] + 0.3f;
                    goal = pos;
                    return JRage;
                }
                health[0] = JkNotch;
                if (lastAct == JFelled) health[1] = JkNotch; else Link.Announce("He stands firm again, and ties one of his boots");
                nextAttack = now + 0.8f;
                SendState(true);
                return -1;
            }
            if (f == 2 && lastAct == JBurn && !jkThird)        // mostly this is the end of him
            {
                jkThird = true;
                if (Third == 2 || Third == 0 && Random.Range(0, 5) != 0) { JackWin(jkPuller); return -1; }
                JkSet(3, -1);
                health[0] = health[1] = health[2] = 0;
                health[Core] = Most(Core);
                Link.Announce("He gets up again. HE SETS THE WHOLE FOREST ON FIRE! Pull the trees with a glowing ring down on him");
                nextAttack = now + Length[kind][JInferno] + 0.5f;
                goal = pos;
                return JInferno;
            }
            if (f == 3 && health[0] >= JkNeed) { JackWin(jkPuller); return -1; }
            if (now < jkStill) { yaw = YawOf(jkFrom - pos); return -1; }
            if (f == 3 && jkLean[0] < 0 && jkLean[1] < 0 && jkLean[2] < 0 && jkGoal < 0)      // no trees left around here: he goes to where some still stand, or nobody could beat him
            {
                int i = Forest.TreeNear(pos, 0f, 3000f);
                if (i >= 0 && Flat(Forest.Tree(i), pos) > 40f)
                {
                    var stands = Forest.Tree(i);
                    WalkTo(stands, 20f * speed, dt);
                    pos = Forest.Around(pos, stands, 5f, Vector3.Distance(was, pos));
                    return -1;
                }
            }
            if (jkGoal >= 0)                                   // on his way to a tree
            {
                if (!Forest.TreeStands(jkTree) || now > jkGoalUntil) { jkGoal = -1; nextAttack = now + 0.3f; return -1; }
                var foot = Forest.Tree(jkTree, out float thick, out _);
                if (Flat(foot, pos) > thick + 10.5f)
                {
                    WalkTo(foot, 15f * speed, dt);
                    pos = Forest.Around(pos, foot, 4.5f, Vector3.Distance(was, pos));
                    if (Flat(foot, pos) > thick + 12f) return -1;
                }
                int what = jkGoal;
                jkGoal = -1;
                JkSet(f, jkTree);
                nextAttack = now + Length[kind][what] + (f == 1 ? 1.1f : 0.6f);
                goal = what == JChop ? foot : Low(T, FloorAt(T, T.y - 1.6f));
                return what;
            }
            if (has && d > 5f) yaw = YawOf(T - pos);
            if (f == 1 && jkStep < 4)                          // how it begins: he fells a tree, stops, sees you, throws his axe, and takes the next tree
            {
                if (jkStep == 0) { jkStep = 1; JkToTree(JChop); return -1; }
                if (now < nextAttack || !has) return -1;
                if (jkStep == 1) { jkStep = 2; nextAttack = now + Length[kind][Roar]; Link.Announce("He stops, and looks at you. He is VERY angry"); return Roar; }
                if (jkStep == 2) { jkStep = 3; nextAttack = now + Length[kind][JThrow] + 0.4f; return JThrow; }
                jkStep = 4;
                if (JkToTree(JSpear)) return -1;
            }
            if (!has || now <= nextAttack)
            {
                if (has && d > (f == 1 ? 34f : 24f)) { WalkTo(T, (f == 1 ? 13f : 17f) * speed, dt); pos = Forest.Around(pos, T, 5f, Vector3.Distance(was, pos)); }
                return -1;
            }
            int pick;
            float high = T.y - pos.y;
            bool close = d < 30f && high < 26f;
            if (f == 1) pick = close ? (r < 0.5f && lastAct != JSpin ? JSpin : JSplit) : lastAct != JThrow && r < 0.34f ? JThrow : lastAct != JSpear && r < 0.68f ? JSpear : lastAct != JLogs && high < 14f && r < 0.86f ? JLogs : lastAct == JSpear ? JThrow : JSpear;
            else if (f == 2) pick = close ? (r < 0.6f && lastAct != JFrenzy ? JFrenzy : JSpray) : lastAct != JRush && r < 0.3f ? JRush : lastAct != JKick && r < 0.6f ? JKick : lastAct != JDrop && r < 0.8f ? JDrop : lastAct != JSpray ? JSpray : JKick;
            else pick = lastAct != JCross && r < 0.26f ? JCross : lastAct != JWaves && r < 0.46f ? JWaves : lastAct != JRain && r < 0.62f ? JRain : lastAct != JRush && r < 0.76f ? JRush : lastAct != JSpear && r < 0.9f ? JSpear : d < 30f ? JFrenzy : JThrow;
            if (pick == JSpear || pick == JKick || pick == JLogs) { if (JkToTree(pick)) return -1; pick = f == 1 ? JThrow : f == 2 ? JDrop : JWaves; }
            if (pick == JSplit || pick == JDrop || pick == JSpray || pick == JWaves || pick == JRain) goal.y = FloorAt(T, T.y - 1.6f);
            if (pick == JDrop) goal = Forest.Free(goal, 6f);
            nextAttack = now + Length[kind][pick] + (f == 1 ? 1.3f : f == 2 ? 0.7f : 0.6f);
            return pick;
        }

        // ---- everyone: what it looks and sounds like ----

        private static void JkAxeAt(Vector3 mid, Quaternion turn)
        {
            if (jkAxe == null)
            {
                var pet = Model("jack");
                var mat = pet != null ? Pets.Paint(pet) : null;
                if (mat == null) return;
                jkAxe = new GameObject("DoggoLeveling_Axe");
                jkAxe.AddComponent<MeshFilter>().sharedMesh = Pets.Shape(pet, 'x');
                var look = jkAxe.AddComponent<MeshRenderer>();
                look.sharedMaterial = mat;
                Detail.Dress(look);
                jkAxe.transform.localScale = Vector3.one * K.Scale;
            }
            jkAxe.transform.SetPositionAndRotation(mid - turn * new Vector3(0f, 0f, 0.75f * K.Scale), turn);
        }

        private static void JkSawLoop(string name, float every, float pitch) { if (Time.time <= jkLoop) return; jkLoop = Time.time + every / pitch - 0.06f; Sfx.Play(name, JkPoint('s', 0f, 0f, 0.3f), 1f, 90f, pitch); }
        private static void JkEdge(Vector3 head, bool have, char g, float a, float b, float reach) { if (have && ToLine(head, JkPoint(g, 0f, 0f, a), JkPoint(g, 0f, 0f, b)) < reach) HurtMe(0, shown); }
        private static void JkSpark(float a, float b, float speed, float life, float size) => AddBit("bspark", JkPoint('s', 0f, 0f, Random.Range(a, b)), Ball * speed, life, size, 0.02f, true);

        private static void JkChopAt(Vector3 p, float pitch)
        {
            Loud("chop", p, 130f, pitch);
            Burst("brock", p, 5, 11f, 0.5f);
            Burst("bleaf", Up(p, 10f), 4, 6f, 1f);
            for (int i = 0; i < 4; i++) Air.Add(Air.BrownLeaf, false, p, Up(Ball * 9f, 6f), 1.8f, 0.5f, 0.4f, Random.Range(-7f, 7f), 0.5f, 12f, Rgba(0xD9B27CFF));
            if (MyHead(out var me)) ShakeHands(0.7f * Mathf.Clamp01(1f - Vector3.Distance(me, p) / 130f), 0.12f);
        }

        private static void JackActs(Vector3 head, bool have)
        {
            float now = Time.time, t = now - actAt, dt = Mathf.Min(Time.deltaTime, 0.1f);
            Vector3 one = Vector3.one, feet = Low(shown, gy), mouth = JkPoint('h', 0f, 0.1f, 0.3f), way = FlatWay(shown, aim), low = aim, trunk = shown;
            int tree = JkNow, f = JkPhase;
            if (tree >= 0) trunk = Forest.Tree(tree);
            if (act != JSpear && act != JKick && jkProp != null) { Away(jkProp); jkProp = null; }
            if (act != JThrow && act != JCross && jkAxe != null) { Away(jkAxe); jkAxe = null; }
            if (act != JDrop && Flat(shown, jkWas) > 0.02f && now > nextStep && moved > 2f)        // his steps
            {
                nextStep = now + (moved > 25f ? 0.3f : 0.52f);
                Loud("step", feet, 60f, 0.55f); Sfx.Play("thud", feet, 0.8f, 60f, 0.8f);
                Air.Dust(feet, 8f);
                if (have) ShakeHands(0.55f * Mathf.Clamp01(1f - Flat(head, shown) / 110f), 0.1f);
            }
            jkWas = shown;
            if (act < 0 && now > jkVoice) { jkVoice = now + Random.Range(5f, 10f); Loud(f == 1 ? "jackhuh" : "jackyell", mouth, 90f, f == 1 ? 0.85f : 0.9f); }
            if (f >= 2 && act != JRage && act != JBurn && act != JInferno && act != JFrenzy && act != JRush && act != JSpray && act != JCrushed && !(act == JKick && t < 1.4f)) JkSawLoop("sawidle", 2.08f, f == 3 ? 1.1f : 1f);
            switch (act)
            {
                case Arrive:
                    if (t < 3.4f && Cue(0, 0.2f)) Loud("snore", mouth, 60f, 0.8f);
                    if (Cue(1, 3.6f)) Loud("jackhuh", mouth, 90f, 0.7f);
                    if (Cue(2, 4.6f)) { Loud("jackyell", mouth, 120f, 0.7f); Air.Dust(feet, 9f); }
                    if (Cue(3, 9f)) { Loud("tink", JkPoint('x', 0f, 0f, 1f), 80f, 0.5f); Loud("jackhuh", mouth, 90f, 0.9f); }
                    if (Cue(4, 12.6f)) { Loud("slam", JkHouse(0f, 26f), 120f, 0.9f); Air.Dust(JkHouse(0f, 28f), 14f); if (Games.Host) Link.Announce("The Giant Lumberjack comes out of his house, and he looks for a tree"); }
                    break;
                case HurtAct:
                case Roar:
                    if (Cue(0, 0.5f)) Loud("jackhuh", mouth, 90f, 0.8f);
                    if (Cue(1, 1.1f)) { Loud("jackyell", mouth, 260f, 0.9f); if (have) ShakeHands(0.8f, 0.7f); for (int i = 0; i < 10; i++) AddBit("bdust", Up(feet, 2f), Ahead(i * 36f) * 26f, 1.2f, 3f, 5f, false); }
                    break;
                case JChop:
                    for (int i = 0; i < 4; i++)
                        if (Cue(i, 0.62f + i * 0.85f)) { JkChopAt(Up(trunk, 6f) + (shown - trunk).normalized * 5f, 0.92f - i * 0.05f); Sfx.Play("jackhuh", mouth, 0.8f, 70f, Random.Range(0.85f, 1f)); }
                    if (Cue(5, 5f)) Loud("jackhuh", mouth, 90f, 0.8f);
                    break;
                case JThrow: JkThrow(t, have, head, feet, mouth, way); break;
                case JSpear:
                case JKick: JkSpear(t, have, head, feet, mouth, way, tree, trunk, f); break;
                case JSpin:
                    if (Cue(0, 0.1f)) Loud("jackyell", mouth, 160f, 1f);
                    if (t > 0.8f && t < 3.7f)
                    {
                        facing += 820f * dt;
                        if (now > jkLoop) { jkLoop = now + 0.72f; Loud("axespin", shown, 100f, 1.2f); }
                        JkEdge(head, have, 'x', -0.4f, 1.4f, 4.6f);
                        if (Random.value < 0.5f) AddBit("bdust", feet + Ahead(Random.Range(0f, 360f)) * 15f, Up(Ball * 14f, 4f), 0.9f, 3f, 5f, false);
                    }
                    break;
                case JSplit:
                    if (Cue(0, 0.1f)) Loud("jackhuh", mouth, 110f, 0.75f);
                    if (Cue(1, 0.9f)) Loud("jackyell", mouth, 200f, 0.95f);
                    if (t > 0.8f && t < 1.35f) JkEdge(head, have, 'x', -0.2f, 1.4f, 4.6f);
                    if (Cue(2, 1.2f))
                    {
                        Vector3 p = feet + way * 15f;
                        JkImpact(p, 24f, "treecrash"); Loud("chop", p, 220f, 0.55f); JkRing(p, 32f, 1f, 4f);
                        for (int b = -1; b <= 1; b++)
                            for (int k = 0; k < 13; k++)
                            {
                                Vector3 q = p + Ahead(YawOf(way) + b * 15f + (Rr() - 0.5f) * 5f) * (5f + k * 8.5f);
                                float h = 9f + Rr() * 6f;
                                JkZone("earthspike", Low(q, low.y), now + 0.12f + k * 0.085f, 0.9f, 5f, h, new Vector3(10f, h, 10f), k % 2 != 0 ? null : "bmark");
                            }
                    }
                    break;
                case JLogs:
                    for (int i = 0; i < 2; i++) if (Cue(i, 0.5f + i * 0.55f)) JkChopAt(Up(trunk, 6f), 0.95f);
                    if (Cue(2, 1.5f)) { Loud("treecrack", trunk, 120f, 1.4f); Loud("treecrash", trunk, 160f, 1.1f); Forest.TreeFell(tree, true); Air.Dust(trunk, 16f); Burst("bleaf", Up(trunk, 30f), 14, 14f, 1.5f); }
                    if (Cue(3, 1.8f))
                    {
                        Vector3 dir = FlatWay(trunk, aim);
                        Loud("jackyell", mouth, 180f, 1f);
                        for (int i = 0; i < 7 && rolls.Count < 14; i++)
                        {
                            float off = (i - 3) * 9f + (Rr() - 0.5f) * 6f;
                            Vector3 d2 = Quaternion.Euler(0f, off, 0f) * dir;
                            var r = new Roll { At = trunk + d2 * 8f, Turn = i };
                            r.Way = d2 * (27f + Rr() * 9f);
                            r.T0 = now + i * 5 % 7 * 0.16f;
                            r.T1 = now + 5.4f + Rr();
                            r.Size = 2.5f + Rr() * 0.7f;
                            rolls.Add(r);
                        }
                    }
                    if (t > 1.8f && t < 4f && now > nextDust) { nextDust = now + 0.5f; Loud("rumble", trunk + way * ((t - 1.8f) * 28f), 90f, 1.1f); }
                    break;
                case JRage:
                    if (Cue(0, 0f)) Loud("jackpain", mouth, 160f, 0.85f);
                    if (Cue(1, 1f)) { Loud("jackrage", mouth, 900f, 0.95f); Sfx.Me("quake", 0.8f); }
                    if (t > 1f && t < 5.2f)                    // every tree around shakes, and leaves and branches come down
                    {
                        Forest.ShakeTrees(shown, 2.6f * Sm((t - 1f) / 0.5f) * (1f - Sm((t - 4.4f) / 0.8f)));
                        if (have)
                        {
                            ShakeHands(0.6f, 0.1f);
                            for (int i = 0; i < 3; i++)
                                Air.Add(Random.Range(0, 3) > 0 ? Air.Leaf : Air.BrownLeaf, false, head + new Vector3(Random.Range(-34f, 34f), Random.Range(8f, 30f), Random.Range(-34f, 34f)), new Vector3(Random.Range(-3f, 3f), -4f, Random.Range(-3f, 3f)), 4f, Random.Range(0.4f, 0.8f), 0.5f, Random.Range(-6f, 6f), 0.6f, 2f, Rgba(0x8A8A7EFF));
                            if (Random.Range(0, 6) == 0) AddBit("trunk", head + new Vector3(Random.Range(-50f, 50f), 45f, Random.Range(-50f, 50f)), new Vector3(0f, -12f, 0f), 3f, Random.Range(0.4f, 1f), 0.02f, true);
                        }
                        if (now > nextDust) { nextDust = now + 0.25f; for (int i = 0; i < 8; i++) AddBit("bdust", Up(feet, 2f), Ahead(Random.Range(0f, 360f)) * 40f, 1.4f, 4f, 7f, false); }
                    }
                    if (Cue(2, 5.3f)) { Forest.ShakeTrees(shown, 0f); Loud("treecrash", feet + Ahead(facing + 90f) * 12f, 90f, 1.4f); }      // he throws the axe away
                    for (int i = 0; i < 3; i++) if (Cue(3 + i, 6f + i * 0.75f)) { Loud("sawcord", JkPoint('s', 0f, 0f, 0.1f), 110f, 1f + i * 0.08f); Air.Smoke(JkPoint('s', 0f, 0.1f, 0.2f), new Vector3(0f, 4f, 0f), 4f, 1.4f, Rgba(0x40404090)); }
                    if (Cue(7, 8f)) { Loud("sawrev", JkPoint('s', 0f, 0f, 0.4f), 300f, 1f); Loud("jackyell", mouth, 260f, 0.95f); if (have) ShakeHands(1f, 0.8f); }
                    break;
                case JRush:
                    if (Cue(0, 0.05f)) { Loud("sawrev", JkPoint('s', 0f, 0f, 0.4f), 260f, 1.05f); Loud("jackyell", mouth, 220f, 0.9f); }
                    if (Cue(1, 0.1f)) for (int i = 1; i < 7; i++) JkZone(null, feet + way * (i * (Mathf.Clamp(Flat(aim, feet) + 40f, 60f, 130f) / 6f)), actAt + 1.1f + 2.3f * i / 6f, 0.01f, 6f, -9f, one, "bmark");      // only shows his way
                    if (t > 0.9f && t < 3.6f)
                    {
                        JkSawLoop("sawcut", 2.18f, 1.05f);
                        JkEdge(head, have, 's', -0.1f, 1.6f, 5f);
                        if (have && t > 1.1f && Flat(head, shown) < 6.5f && head.y < shown.y + 24f && head.y > shown.y - 3f) HurtMe(0, shown);
                        if (Random.value < 0.5f) AddBit("bdust", feet, Up(way * -14f, 5f), 1f, 4f, 7f, false);
                        JkSpark(1.4f, 1.4f, 14f, 0.7f, 1f);
                    }
                    break;
                case JFrenzy:
                    if (Cue(0, 0.05f)) Loud("sawrev", JkPoint('s', 0f, 0f, 0.4f), 220f, 1.1f);
                    if (Cue(1, 0.7f)) Loud("jackyell", mouth, 200f, 1.1f);
                    for (int i = 0; i < 4; i++) if (Cue(2 + i, 0.9f + i * 0.95f)) Loud("launch", shown, 120f, 0.9f);
                    if (t > 0.8f && t < 4.8f)
                    {
                        JkSawLoop("sawcut", 2.18f, 1.15f);
                        JkEdge(head, have, 's', -0.1f, 1.7f, 4.6f);
                        if (f == 3) JkEdge(head, have, 'x', -0.2f, 1.4f, 4.4f);
                        if (Random.value < 0.5f) JkSpark(0.4f, 1.5f, 10f, 0.5f, 0.9f);
                    }
                    break;
                case JSpray:
                {
                    Vector3 tip = Low(JkPoint('s', 0f, 0f, 1.5f), gy);
                    if (Cue(0, 0.05f)) Loud("sawrev", tip, 220f, 0.9f);
                    if (t > 0.7f && t < 3.4f)
                    {
                        JkSawLoop("sawcut", 2.18f, 0.85f);
                        JkEdge(head, have, 's', -0.1f, 1.7f, 4.6f);
                        for (int i = 0; i < 3; i++) Air.Add(Random.Range(0, 6), false, tip, Up(way * Random.Range(14f, 34f) + Ball * 9f, Random.Range(6f, 18f)), 1.6f, 1.4f, 4f, Random.Range(-1f, 1f), 0.7f, 14f, Rgba(0x6A5A46E0));
                    }
                    for (int i = 0; i < 9; i++)
                    {
                        if (!Cue(1 + i, 0.8f + i * 0.28f)) continue;
                        for (int k = 0; k < 2; k++)
                        {
                            Vector3 to = Around(low, k > 0 ? 3f : 0f, k > 0 ? 22f : 9f);
                            to.y = FloorAt(to, low.y);
                            Hazard(Shot, k > 0 ? "lump" : "brock", tip, to, now, now + 1f + Rr() * 0.35f, 0f, 7f, 16f, one * (k > 0 ? 2.2f : 4f), "bmark", 0);
                        }
                    }
                    break;
                }
                case JDrop:
                    if (Cue(0, 0.05f)) { Loud("sawrev", JkPoint('s', 0f, 0f, 0.4f), 240f, 1.1f); JkZone(null, low, actAt + 2.15f, 0.3f, 15f, 12f, one, "bmark"); }
                    if (Cue(1, 0.9f)) { Loud("jackyell", mouth, 240f, 1f); Loud("launch", feet, 160f, 0.6f); Air.Dust(feet, 18f); }
                    if (Cue(2, 2.15f))
                    {
                        JkImpact(low, 30f, "treecrash"); Loud("quake", low, 260f, 1.2f); JkRing(low, 36f, 1.25f, 4.5f);
                        float turn = YawOf(way);
                        for (int b = 0; b < 6; b++)
                            for (int k = 0; k < 7; k++) { float h = 8f + Rr() * 5f; JkZone("earthspike", low + Ahead(b * 60f + turn) * (13f + k * 8f), now + 0.15f + k * 0.09f, 0.8f, 4.5f, h, new Vector3(9f, h, 9f), null); }
                    }
                    if (t > 2.15f && t < 3.2f) { JkSawLoop("sawcut", 2.18f, 0.9f); JkSpark(1.3f, 1.5f, 12f, 0.9f, 1f); }
                    break;
                case JWobble:
                    if (Cue(0, 0f)) { Loud("jackpain", mouth, 160f, 1f); Loud("treecrack", Up(feet, 2f), 120f, 1.2f); }
                    if (Cue(1, 3f) || Cue(2, 5.6f)) { Loud("treecrack", Up(feet, 2f), 120f, 1f); Loud("jackhuh", mouth, 90f, 1.1f); }
                    break;
                case JFelled:
                {
                    Vector3 end = feet + way * 24f, middle = Vector3.Lerp(feet, end, 0.55f);
                    if (Cue(0, 0.05f)) { Loud("treecrack", Up(feet, 2f), 160f, 0.9f); Loud("jackpain", mouth, 200f, 0.8f); }
                    if (Cue(1, 0.4f)) JkZone(null, feet + way * 14f, actAt + 1.45f, 0.3f, 13f, 9f, one, "bmark");
                    if (Cue(2, 1.45f)) { JkImpact(middle, 34f, "treecrash"); Loud("quake", feet, 260f, 1.1f); JkRing(middle, 34f, 0.8f, 3.5f); for (int i = 0; i < 6; i++) Air.Dust(Vector3.Lerp(feet, end, i / 5f) + Ball * 5f, 13f); }
                    if (Cue(3, 2.4f)) Loud("jackpain", mouth, 120f, 0.7f);
                    if (Cue(4, 7.6f)) Loud("jackyell", mouth, 160f, 0.9f);
                    break;
                }
                case JBurn:
                    if (Cue(0, 0f)) { Loud("ignite", Up(shown, 12f), 300f, 0.8f); Loud("jackpain", mouth, 220f, 1.1f); if (have) ShakeHands(1f, 0.5f); Burst("burst", Up(shown, 12f), 16, 14f, 4f); }
                    if (Cue(1, 1.2f)) Loud("jackrage", mouth, 400f, 1.15f);
                    if (Cue(2, 5.4f)) Loud("jackpain", mouth, 220f, 0.9f);
                    if (Cue(3, 7.4f)) JkImpact(feet + Ahead(facing) * 12f, 30f, "treecrash");
                    break;
                case JInferno:
                    if (Cue(0, 0.1f)) Loud("jackhuh", mouth, 160f, 0.6f);
                    if (Cue(1, 2f)) { Loud("jackrage", mouth, 1000f, 0.8f); Loud("ignite", Up(shown, 12f), 500f, 0.6f); Sfx.Me("quake", 1f); if (have) ShakeHands(1f, 1.5f); }
                    if (Cue(2, 2.6f)) { JkRing(feet, 44f, 1.8f, 0f); for (int i = 0; i < 24; i++) Air.Fire(feet + Ahead(i * 15f) * 12f, Up(Ahead(i * 15f) * 26f, 2f), 6f, 1.6f); }
                    if (t > 2f && t < 5.5f) Forest.ShakeTrees(shown, 1.6f * (1f - Sm((t - 4.6f) / 0.8f)));
                    if (Cue(3, 5.6f)) { Forest.ShakeTrees(shown, 0f); Loud("sawrev", JkPoint('s', 0f, 0f, 0.4f), 300f, 0.9f); Loud("tink", JkPoint('x', 0f, 0f, 1f), 120f, 0.5f); }
                    break;
                case JCross:                                   // the axe flies around him while he comes at you with the saw
                    if (Cue(0, 0.1f)) Loud("jackyell", mouth, 220f, 1f);
                    if (Cue(1, 0.75f)) Loud("launch", shown, 140f, 0.8f);
                    if (t > 0.8f && t < 6.3f)
                    {
                        float k = Mathf.Clamp01((t - 0.8f) / 1.4f) * Mathf.Clamp01(6.3f - t), a = t * 175f;
                        Vector3 p = Up(feet, 9f + 5f * Mathf.Sin(t * 2.1f)) + Ahead(a) * (10f + 34f * Sm(k));
                        JkAxeAt(p, Quaternion.Euler(0f, a + 90f, 78f) * Quaternion.Euler(t * 1150f % 360f, 0f, 0f));
                        if (now > nextDust) { nextDust = now + 0.75f; Sfx.Play("axespin", p, 1f, 90f, 1.1f); }
                        if (have && Vector3.Distance(head, p) < 7.5f) HurtMe(0, p);
                        Air.Fire(p, Vector3.up, 3.4f, 0.6f);
                        JkEdge(head, have, 's', -0.1f, 1.7f, 4.6f);
                    }
                    if (Cue(2, 6.3f)) { Loud("slam", shown, 90f, 1.3f); Away(jkAxe); jkAxe = null; }
                    break;
                case JWaves:                                   // the saw through the ground, three times: rings of fire
                    if (Cue(0, 0.05f)) Loud("sawrev", shown, 240f, 0.85f);
                    for (int i = 0; i < 3; i++)
                    {
                        float q = t - 1f - i * 1.05f;
                        if (Cue(1 + i, 1f + i * 1.05f)) { JkImpact(feet + way * 10f, 18f, "slam"); Loud("ignite", feet, 220f, 1f); Hazard(Ring, null, feet, feet, now, now, now + 2.6f, 27f, 3.4f, one, null, 0); }
                        if (q > 0f && q < 2.6f) for (int k = 0; k < 5; k++) { float a = Random.Range(0f, 360f); Air.Fire(Up(feet, 0.8f) + Ahead(a) * (q * 27f), Ahead(a) * 20f, 3.6f, 0.5f); }
                    }
                    break;
                case JRain:
                    if (Cue(0, 0.05f)) Loud("jackhuh", mouth, 140f, 0.7f);
                    if (Cue(1, 0.9f))
                    {
                        JkImpact(feet, 26f, "treecrash"); Loud("jackyell", mouth, 260f, 0.8f); Forest.ShakeTrees(shown, 2f);
                        for (int i = 0; i < 26; i++)
                        {
                            Vector3 p = Around(low, i < 3 ? 0f : 6f, i < 3 ? 6f : 58f);
                            p.y = FloorAt(p, low.y);
                            float x = Rr() * 12f - 6f, z = Rr() * 12f - 6f, w = now + 1.1f + i * 0.1f;
                            Hazard(Shot, "fireball", p + new Vector3(x, 62f, z), p, w - 1f, w, 0f, 6.5f, 0f, one * 5f, "bmark", 0);
                        }
                    }
                    if (Cue(2, 2.2f)) Forest.ShakeTrees(shown, 0f);
                    break;
                case JCrushed:
                {
                    bool last = health[0] >= JkNeed;
                    if (Cue(0, 0f)) { Loud("jackpain", mouth, 260f, 0.8f); JkImpact(feet, 26f, "slam"); Burst("burst", Up(shown, 10f), 14, 16f, 4f); }
                    if (Cue(1, 2.2f)) Loud(last ? "jackrage" : "jackyell", mouth, 300f, last ? 0.65f : 0.85f);
                    break;
                }
            }
        }

        /// <summary>The axe flies there, stays in the ground for a moment and comes back into his hand.</summary>
        private static void JkThrow(float t, bool have, Vector3 head, Vector3 feet, Vector3 mouth, Vector3 way)
        {
            bool up = aim.y - gy > 12f;                        // you are high: through where you are, and down behind you
            float far = Vector3.Distance(aim, shown), fly = Mathf.Clamp(far / 85f, 0.7f, 1.7f), hit = 1.5f + fly, back = hit + 0.8f, homeAt = back + Mathf.Clamp(far / 95f, 0.7f, 1.5f), now = Time.time;
            Vector3 hand = JkPoint('v', 0f, -0.5f, 0.1f), end = aim + way * (up ? 22f : 0f);
            end.y = FloorAt(end, up ? gy : aim.y - 1.6f);
            if (Cue(0, 0.1f)) { Loud("jackhuh", mouth, 100f, 0.8f); JkZone(null, end, actAt + hit, 0.3f, 17f, 16f, Vector3.one, "bmark"); }
            if (Cue(1, 1.4f)) { Loud("jackyell", mouth, 200f, 1.05f); Loud("launch", hand, 120f, 0.8f); jkFrom = hand; }
            if (Cue(2, hit))
            {
                JkImpact(end, 26f, "treecrash"); Loud("chop", end, 200f, 0.6f); JkRing(end, 38f, 0.95f, 4.5f);
                for (int i = 0; i < 6; i++) JkZone("earthspike", end + Ahead(i * 60f + Rr() * 30f) * 14f, now + 0.12f, 0.9f, 5f, 9f, Vector3.one * 9f, null);
            }
            if (Cue(3, homeAt)) { Loud("slam", hand, 80f, 1.3f); Loud("jackhuh", mouth, 90f, 1f); Away(jkAxe); jkAxe = null; }
            if (t <= 1.5f || t >= homeAt) return;
            Vector3 p;
            Quaternion q = Quaternion.Euler(0f, YawOf(way), 0f) * Quaternion.Euler(t * 1150f % 360f, 0f, 0f);
            if (t < hit)
            {
                float k = (t - 1.5f) / fly;
                p = up ? k < 0.75f ? Vector3.Lerp(jkFrom, aim, k / 0.75f) : Vector3.Lerp(aim, end, (k - 0.75f) / 0.25f) : Up(Vector3.Lerp(jkFrom, end, k), Mathf.Sin(k * Mathf.PI) * 9f);
            }
            else if (t < back) { p = Up(end, 4f); q = Quaternion.Euler(0f, YawOf(way), 0f) * Quaternion.Euler(132f, 0f, 0f); }
            else { float k = Mathf.Clamp01((t - back) / (homeAt - back)); p = Up(Vector3.Lerp(Up(end, 4f), hand, Sm(k)), 6f * Mathf.Sin(k * Mathf.PI)); }
            JkAxeAt(p, q);
            if (t >= hit && t <= back) return;
            if (now > jkLoop) { jkLoop = now + 0.8f; Sfx.Play("axespin", p, 1f, 90f, 1.1f); }
            if (have && Vector3.Distance(head, p) < 7.5f) HurtMe(0, p);
            if (Random.value < 0.5f) Air.Smoke(p, Vector3.zero, 4f, 0.5f, Rgba(0xDDE4E850));
        }

        /// <summary>He cuts a tree off and throws it like a spear, or kicks it so that it bounces on.</summary>
        private static void JkSpear(float t, bool have, Vector3 head, Vector3 feet, Vector3 mouth, Vector3 way, int tree, Vector3 trunk, int f)
        {
            bool kick = act == JKick;
            Vector3 low = aim, one = Vector3.one, side = Vector3.Cross(Vector3.up, way).normalized;
            float cut = kick ? 1.35f : 1.6f, go = kick ? 1.95f : 3.3f, fly = Mathf.Clamp(Vector3.Distance(aim, shown) / (kick ? 75f : 105f), 0.5f, 1.5f), hit = go + fly;
            Vector3 hand = kick ? Up(feet, 5f) + way * 7f : Up(JkPoint('v', 0f, -0.5f, 0.1f), 1f), chopped = Up(trunk, 5f) + (shown - trunk).normalized * 4f, over = low + way * 26f, over2 = low + way * 50f;
            over.y = FloorAt(over, low.y); over2.y = FloorAt(over2, low.y);
            if (kick)
            {
                if (t < cut) { JkSawLoop("sawcut", 2.18f, 1f); for (int i = 0; i < 2; i++) Air.Add(Random.Range(0, 6), false, chopped, Up(Ball * 9f, 5f), 0.9f, 0.8f, 2f, 1f, 1f, 9f, Rgba(0xD9B27CD0)); }
            }
            else for (int i = 0; i < 2; i++) if (Cue(i, 0.5f + i * 0.55f)) JkChopAt(chopped, 0.95f);
            if (Cue(2, cut)) { Loud("treecrack", chopped, 120f, 1.4f); Forest.TreeFell(tree, true); Air.Dust(trunk, 11f); Burst("bleaf", Up(trunk, 30f), 12, 12f, 1.5f); }
            if (Cue(3, kick ? 0.2f : 1.9f))
            {
                JkZone(null, low, actAt + hit, 0.3f, 12f, 14f, one, "bmark");
                if (kick) { JkZone(null, over, actAt + hit + 0.55f, 0.3f, 11f, 12f, one, "bmark"); JkZone(null, over2, actAt + hit + 1.05f, 0.3f, 10f, 12f, one, "bmark"); }
            }
            if (Cue(4, go)) { Loud("jackyell", mouth, 200f, 1.1f); Loud(kick ? "slam" : "launch", hand, 130f, 0.7f); jkFrom = hand; if (kick) Air.Dust(hand, 12f); }
            if (t > cut && t < go)
            {
                float k = Sm((t - cut) / (kick ? 0.5f : 0.9f));
                JkHoldTree(tree, Vector3.Lerp(Up(trunk, 6f), hand, k), kick ? side : Vector3.Lerp(Vector3.down, Up(way, 0.12f), k), 0f);
                return;
            }
            if (t < go || jkProp == null) return;
            Vector3 p, d;
            if (t < hit) { float k = (t - go) / fly, rise = kick ? 7f : 11f; p = Up(Vector3.Lerp(jkFrom, low, k), rise * 4f * k * (1f - k)); d = Up(low - jkFrom, rise * 4f * (1f - 2f * k)); }
            else if (kick && t < hit + 0.55f) { float k = (t - hit) / 0.55f; p = Up(Vector3.Lerp(low, over, k), 24f * k * (1f - k)); d = way; }
            else if (kick && t < hit + 1.05f) { float k = (t - hit - 0.55f) / 0.5f; p = Up(Vector3.Lerp(over, over2, k), 16f * k * (1f - k)); d = way; }
            else { p = kick ? over2 : low; d = way; }
            if (kick) { float w = t * 7f; d = side * Mathf.Cos(w * 0.35f) + way * (Mathf.Sin(w * 0.35f) * Mathf.Cos(w)) + Vector3.up * (0.5f * Mathf.Sin(w)); p = Up(p, 3f); }
            JkHoldTree(tree, p, d, t * 90f);
            Vector3 n2 = d.normalized;
            if (have && ToLine(head, p - n2 * 26f, p + n2 * 9f) < 5.2f && t < hit + (kick ? 1.05f : 0.1f)) HurtMe(0, p);
            if (f == 3) Air.Fire(p - n2 * Random.Range(-6f, 24f), new Vector3(0f, 2f, 0f), 3f, 0.8f);
            if (Cue(5, hit)) { JkImpact(low, 22f, "treecrash"); JkRing(low, 34f, 0.8f, 4f); if (!kick) JkLeaveTree(9f); }
            if (kick && Cue(6, hit + 0.55f)) JkImpact(over, 17f, "treecrash");
            if (kick && Cue(7, hit + 1.05f)) { JkImpact(over2, 15f, "treecrash"); JkLeaveTree(6f); }
        }

        private static void JkFlames(int n)
        {
            const string on = "bbbhlruv1234";
            for (int i = 0; i < n; i++)
                Air.Fire(JkPoint(on[Random.Range(0, on.Length)], Random.Range(-0.22f, 0.22f), Random.Range(-0.35f, 0.25f), Random.Range(-0.25f, 0.25f)), new Vector3(Random.Range(-2f, 2f), Random.Range(5f, 10f), Random.Range(-2f, 2f)), Random.Range(2.6f, 5f), Random.Range(0.5f, 0.9f));
        }

        /// <summary>He lies there and burns out.</summary>
        private static void JackDying()
        {
            if (Time.time > jkNextFlame) { jkNextFlame = Time.time + (Detail.Level < 2 ? 0.1f : 0.05f); JkFlames(2); }
            if (Time.time > jkFireLoop) { jkFireLoop = Time.time + 3.9f; Loud("woodfire", Up(shown, 6f), 90f, 1f); }
        }

        private static void JkShow(char g, bool there) { if (part.TryGetValue(g, out var tr) && tr != null && tr.gameObject.activeSelf != there) tr.gameObject.SetActive(there); }

        /// <summary>Everyone, every frame: what he carries, the fire, the trees he has notched, and my own hooks.</summary>
        private static void JackTick()
        {
            float now = Time.time, dt = Mathf.Min(Time.deltaTime, 0.1f), t = act >= 0 ? now - actAt : 0f;
            int f = JkPhase;
            bool have = MyHead(out var head);
            JkShow('x', jkAxe == null && (act == Arrive ? t > 9f : f == 1 || (f == 2 ? act == JRage && t < 5.3f : act != JInferno || t > 5.4f)));
            JkShow('s', f == 3 || f == 2 && (act != JRage || t > 5.6f));
            JkShow('5', f == 1 && health[0] > 0 && act != Arrive);
            JkShow('6', f == 1 && health[1] > 0 && act != Arrive);
            for (int i = 0; i < 3; i++) JkShow("ABC"[i], f != 3 && act != JBurn && (f != 2 || health[i] > 0));
            for (int i = 0; i < 3; i++)                        // a can bursts open
            {
                bool full = f != 2 || health[i] > 0;
                if (had[i] && !full && act != JRage) { Vector3 c = JkCan(i); Loud("break", c, 90f, 0.7f); Loud("sizzle", c, 80f, 0.7f); Burst("bgoo", c, 10, 9f, 1.6f); Burst("brock", c, 6, 12f, 0.8f); }
                had[i] = full;
                if (!full && now > jkNextDrip) { jkNextDrip = now + 0.07f; Air.Add(Air.Slime, false, Up(shown, Random.Range(6f, 19f)) + Ball * 4f, new Vector3(Random.Range(-1f, 1f), -2f, Random.Range(-1f, 1f)), 1.1f, 0.9f, 0.5f, 0f, 0.1f, 14f, Rgba(0xC87A20F0)); }
            }
            if (f == 1 && act != Arrive) for (int i = 0; i < 2; i++) if (health[i] > 0 && Random.Range(0, 9) == 0) Air.Add(Air.Glow, true, SpotAt(i), new Vector3(0f, 1.5f, 0f), 0.7f, 4f, 2f, 0f, 0.5f, 0f, Rgba(0xFF9A3050));
            // fire: on him, and in the last phase everywhere
            bool burning = act == JBurn || f == 3, all = f == 3 && (act != JInferno || t > 2.2f);
            Sky.Burn(all ? 1f : 0f);
            if (burning && now > jkNextFlame)
            {
                jkNextFlame = now + (Detail.Level < 2 ? 0.12f : 0.055f);
                JkFlames(act == JBurn ? 3 : 1);
                if (Random.Range(0, 3) == 0) Air.Smoke(Up(shown, 22f), new Vector3(0f, 8f, 0f), 10f, 2.6f, Rgba(0x26222090));
            }
            if (burning && now > jkFireLoop) { jkFireLoop = now + 3.95f; Loud("woodfire", Up(shown, 8f), 110f, 1f); if (all && have) Sfx.Play("woodfire", head + new Vector3(Random.Range(-20f, 20f), 4f, Random.Range(-20f, 20f)), 0.8f, 40f, 0.8f); }
            for (int i = 0; all && have && i < (Detail.Level < 2 ? 1 : Detail.Level > 3 ? 5 : 3); i++)      // the trunks around you burn, and embers fly
            {
                int k = Forest.TreeAny(head, 120f);
                if (k < 0) break;
                var foot = Forest.Tree(k, out float thick, out _);
                var p = foot + Quaternion.Euler(0f, Random.Range(-70f, 70f), 0f) * FlatWay(foot, head) * (thick * 0.95f);
                p.y += Random.Range(0f, 34f);
                Air.Fire(p, new Vector3(0f, Random.Range(6f, 11f), 0f), Random.Range(3.5f, 7.5f), Random.Range(0.7f, 1.2f));
                if (Random.value < 0.5f) Air.Add(Air.Star, true, head + new Vector3(Random.Range(-22f, 22f), Random.Range(-6f, 12f), Random.Range(-22f, 22f)), new Vector3(Random.Range(-4f, 4f), Random.Range(1f, 6f), Random.Range(-4f, 4f)), 2.4f, 0.22f, 0.05f, 4f, 0.1f, -0.6f, Rgba(0xFFA040FF));
            }
            // the trees he has notched: a glowing ring around each
            int pull = -1;
            float holdFor = 1.3f;
            bool hooked = HooksAt(out var l, out var r);
            for (int i = 0; i < 3; i++)
            {
                int k = f == 3 && act != JInferno ? jkLean[i] : -1;
                if (k < 0 || !Forest.TreeStands(k)) { if (jkBand[i] != null) { Away(jkBand[i]); jkBand[i] = null; } continue; }
                var foot = Forest.Tree(k, out float thick, out _);
                if (jkBand[i] == null) jkBand[i] = Thing("jnotch");
                if (jkBand[i] != null)
                {
                    jkBand[i].transform.SetPositionAndRotation(Up(foot, 9f), Quaternion.Euler(0f, now * 40f % 360f, 0f));
                    jkBand[i].transform.localScale = Vector3.one * (thick * (1.08f + 0.06f * Mathf.Sin(now * 6f + i)));
                }
                if (Random.Range(0, 4) == 0) Air.Add(Air.Glow, true, Up(foot, 9f) + Ahead(Random.Range(0f, 360f)) * thick, new Vector3(0f, 3f, 0f), 0.8f, 5f, 2f, 0f, 0.5f, 0f, Rgba(0xFFA03070));
                if (hooked && Flat(l, foot) < thick + 4f && Flat(r, foot) < thick + 4f) pull = 500 + i;
            }
            if (act == JWobble && t < 8.7f && have && hooked)
            {
                bool a = Flat(l, shown) < 9f && l.y > gy - 2f && l.y < gy + 29f, b = Flat(r, shown) < 9f && r.y > gy - 2f && r.y < gy + 29f;
                if (a && b) { if (Flat(head, shown) > 7f) { pull = 300; holdFor = 0.8f; } else Word("Further away! You can't pull from here"); }
                else if (a || b) Word("BOTH hooks into him");
            }
            if (pull != jkPulling)
            {
                if (pull < 0 && jkHeld > 0.3f) Plugin.Show("Your hooks came loose: hold on with both");
                jkPulling = pull;
                jkHeld = 0f;
                if (pull >= 0) Sfx.Me("tink", 0.6f);
            }
            if (pull >= 0 && jkHeld >= 0f)
            {
                jkHeld += dt;
                float k = Mathf.Clamp01(jkHeld / holdFor);
                ShakeHands(0.4f + 0.5f * k, 0.1f);
                if (now > jkStrain) { jkStrain = now + 1.4f; Sfx.Me("strain", 0.9f); }
                if (now > jkSaid) { jkSaid = now + 0.3f; Plugin.Show($"{(pull == 300 ? "He tips over..." : "The tree gives way...")} {(int)(k * 100f)}%"); }
                if (pull >= 500) { int tree = jkLean[pull - 500]; Forest.TreeLean(tree, YawOf(shown - Forest.Tree(tree)), jkHeld * 3f); }
                if (jkHeld > holdFor) { jkHeld = -1f; SayHit(pull, 1); }
            }
            JkFellsTick(head, have);
            JkRollsTick(head, have, dt);
            for (int i = lying.Count - 1; i >= 0; i--)
            {
                if (now <= lying[i].Until) continue;
                if (lying[i].Go != null) Air.Dust(lying[i].Go.transform.position, 9f);
                Away(lying[i].Go);
                lying.RemoveAt(i);
            }
        }

        private static void JackMessage(PunPlayer from, string what, object[] d)
        {
            if (!from.IsMasterClient || Games.Host || !on || kind != Jack) return;
            if (what == "beastfall") { if (d.Length > 3 && d[1] is int tree && d[2] is float dir && Ok(dir)) JkFell(tree, dir % 360f); return; }
            if (d.Length < 2 || !(d[1] is int[] l) || l.Length < 3) return;
            for (int i = 0; i < 3; i++) jkLean[i] = Forest.TreeStands(l[i]) ? l[i] : -1;
            for (int i = 3; i < l.Length && i < 160; i++) Forest.TreeFell(l[i], true);
        }

        /// <summary>How he stands: arms, legs, axe and saw.</summary>
        private static void JackLimbs(float t, float w, ref float sl, ref float sr, ref float el, ref float er, ref float zl, ref float zr, ref float hl, ref float hr, ref float kl, ref float kr, ref float pitch, ref float roll, ref float lift, ref float nod)
        {
            int f = JkPhase;
            float axe = 0f, saw = 62f, sawY = -8f, s = Mathf.Sin(stride), going = Mathf.Clamp01(moved / 4f);
            if (dying > 0f)                                    // he lies where he fell
            {
                pitch = 87f; lift = 0.22f; sl = -150f; sr = -165f; zl = -24f; zr = 20f; el = er = -14f; hl = 6f; hr = -4f; kl = kr = 8f; nod = 10f;
                Turn('x', 86f, 0f, 0f); Turn('s', 88f, 0f, 0f);
                return;
            }
            if (f >= 2 && act != JRage && act != JBurn)        // the saw in front of him; in the last phase the axe in the other hand
            {
                sl = -26f + 6f * s * going; el = -62f; zl = 14f;
                if (f == 2) { sr = -44f; er = -54f; zr = -28f; } else { sr = -34f - 20f * s * going; er = -22f; zr = 12f; }
                pitch = 7f * going + 3f;
            }
            else if (f == 1) { sr = -18f + 14f * s * going; er = -20f; axe = -10f; pitch = 6f * going; }
            if (going > 0.5f && moved > 24f) { hl *= 1.5f; hr *= 1.5f; pitch += 10f; }
            float U(float a, float b) => Sm((t - a) / (b - a));
            float Pulse(float a, float b, float c, float d) => U(a, b) * (1f - U(c, d));
            float Wave(float speed) => Mathf.Sin(t * speed);
            switch (act)
            {
                case Arrive:
                {
                    float sit = 1f - U(3.6f, 5.4f), reach = Pulse(8f, 8.8f, 9.2f, 9.8f), duck = Pulse(11.4f, 12f, 13f, 13.6f), sway = 4f * Mathf.Sin(w * 0.28f);
                    if (t < 5.6f)
                    {
                        lift = -0.86f * sit; hr = -92f * sit; hl = -86f * sit; kr = 62f * sit; kl = 54f * sit; sl = sr = -26f * sit; el = er = -50f * sit; zl = 8f; zr = -8f;
                        pitch = 14f * sit + (t < 3.6f ? sway * 0.4f : 0f) + 16f * Pulse(3.8f, 4.4f, 4.8f, 5.5f);
                        nod = t < 3.6f ? 30f + sway : 10f * sit;
                    }
                    else { sr = -18f - 92f * reach; er = -20f + 10f * reach; pitch = 26f * duck + 6f * going; nod = -14f * duck; }
                    break;
                }
                case Roar:
                case HurtAct:
                {
                    float look = Pulse(0.1f, 0.5f, 0.8f, 1.1f), k = Pulse(1f, 1.25f, 2.1f, 2.6f), shiver = k * 2f * Wave(41f);
                    sr = -30f - 40f * k; sl = -10f - 40f * k; zl = -36f * k; zr = 36f * k; el = er = -40f * k - 10f; pitch = -4f * look + 16f * k + shiver; nod = -6f * look - 18f * k + shiver;
                    break;
                }
                case JChop:
                case JSpear:
                case JLogs:
                {
                    float beat = act == JChop ? 0.85f : 0.55f, first = act == JChop ? 0.62f : 0.5f, q = t - first + beat * 0.8f, end = first + (act == JChop ? 3 : 1) * beat + 0.3f;
                    if (t < end)
                    {
                        float k = q < 0f ? 0f : q % beat / beat, up = k < 0.72f ? Sm(k / 0.5f) : 1f - Mathf.Clamp01((k - 0.72f) / 0.08f);      // up slowly, down like lightning
                        sr = -24f - 132f * up; er = -14f - 34f * up; sl = -30f - 112f * up; el = -26f - 34f * up; zr = -14f - 6f * up; zl = 22f + 6f * up; pitch = 24f - 36f * up; roll = -7f * up; hr = -16f; hl = 18f; kr = 12f; kl = 6f; nod = -8f * up;
                    }
                    else if (act == JSpear)
                    {
                        float hold = t < 3.26f ? U(1.6f, 2.5f) : 0f, thrown = Mathf.Clamp01((t - 3.26f) / 0.1f) * (1f - U(3.9f, 4.6f));
                        sr = -166f * hold - 50f * thrown - 20f * (1f - hold); er = -26f * hold - 8f; zr = 14f * hold; sl = -64f * hold + 30f * thrown; el = -20f; zl = -22f * hold; pitch = -15f * hold + 30f * thrown;
                        hr = 22f * hold - 26f * thrown; hl = -24f * hold + 26f * thrown; kl = 14f; nod = -8f * hold;
                    }
                    else { float k = Pulse(1.6f, 1.75f, 2f, 2.6f); hr = -62f * k; kr = 26f * k; pitch = -12f * k; sl = sr = -30f; }      // a kick sends the logs off
                    break;
                }
                case JThrow:
                {
                    float far = Vector3.Distance(aim, shown), homeAt = 1.5f + Mathf.Clamp(far / 85f, 0.7f, 1.7f) + 0.8f + Mathf.Clamp(far / 95f, 0.7f, 1.5f);
                    float wind = t < 1.42f ? U(0.1f, 1.1f) : 0f, thrown = Mathf.Clamp01((t - 1.42f) / 0.09f) * (1f - U(2.1f, 2.8f)), ready = Pulse(homeAt - 0.5f, homeAt - 0.1f, homeAt, homeAt + 0.4f);
                    sr = -172f * wind - 46f * thrown - 100f * ready - 10f; er = -52f * wind - 6f; zr = -6f * wind + 10f * ready; sl = -64f * wind + 34f * thrown; zl = -20f * wind; el = -16f; pitch = -20f * wind + 30f * thrown - 6f * ready;
                    roll = 9f * wind; hl = -34f * wind + 24f * thrown; kl = 20f * wind; hr = 24f * wind - 24f * thrown; nod = -6f * wind; axe = -40f * wind;
                    break;
                }
                case JSpin: { float k = Pulse(0.3f, 0.8f, 3.6f, 4.1f); sr = -78f * k; zr = 62f * k; er = -8f; sl = -30f * k; zl = -62f * k; pitch = 12f * k; axe = 85f * k; kl = kr = 16f * k; hl = hr = -12f * k; break; }
                case JSplit:
                {
                    float up = t < 1.08f ? U(0.1f, 0.95f) : 0f, down = Mathf.Clamp01((t - 1.08f) / 0.12f) * (1f - U(2.3f, 2.9f));
                    sr = -170f * up - 44f * down; er = -44f * up; sl = -160f * up - 48f * down; el = -52f * up - 10f * down; zl = 14f; zr = -10f; pitch = -24f * up + 46f * down; lift = 0.14f * up - 0.1f * down; kl = kr = 30f * down; hl = hr = -26f * down; axe = 10f * down;
                    break;
                }
                case JRage:
                {
                    float bent = Pulse(0f, 0.5f, 0.8f, 1.1f), k = Pulse(0.9f, 1.4f, 4.8f, 5.3f), shiver = k * 2.2f * Wave(39f), hold = U(5.5f, 5.9f);
                    float cord = t > 5.8f && t < 7.7f ? Mathf.Max(0f, Mathf.Sin((t - 5.8f) / 0.75f * 2f * Mathf.PI - 1.4f)) : 0f;
                    pitch = 30f * bent - 18f * k + shiver + (t < 7.8f ? 12f * hold : 0f); nod = 20f * bent - 34f * k + shiver; sl = -40f * k - 28f * hold; sr = -40f * k - (30f + 20f * cord) * hold; zl = -62f * k + 12f * hold; zr = 62f * k + 16f * cord;
                    el = -26f * k - 66f * hold; er = -26f * k - (40f + 62f * cord) * hold; roll = shiver * 0.5f;
                    if (t > 7.9f) { sl = -100f; el = -30f; sr = -60f; er = -50f; zr = -20f; nod = -20f; pitch = -8f; saw = 40f; }
                    break;
                }
                case JRush:
                {
                    float k = Pulse(0.2f, 0.8f, 3.5f, 4.2f);
                    pitch = 26f * k; sl = -52f * k - 20f; el = -34f; zl = 10f; nod = -20f * k; saw = 66f;
                    if (f == 2) { sr = -60f * k - 10f; er = -42f; zr = -28f; } else { sr = -140f * k; er = -20f; }
                    break;
                }
                case JKick:
                {
                    float cut = Pulse(0f, 0.3f, 1.3f, 1.5f), wind = Pulse(1.4f, 1.7f, 1.85f, 1.93f), kick = Mathf.Clamp01((t - 1.88f) / 0.08f) * (1f - U(2.3f, 2.8f));
                    sl = -46f * cut - 20f; el = -30f; zl = 10f; pitch = 18f * cut + 8f * wind - 20f * kick; hr = 42f * wind - 88f * kick; kr = 60f * wind + 8f * kick; hl = 6f; sr = -30f + 40f * kick; saw = 60f; sawY = 2f * Wave(30f) * cut - 8f;
                    break;
                }
                case JFrenzy:
                {
                    float q = (t - 0.9f) / 0.95f, on = Pulse(0.4f, 0.9f, 4.6f, 5.1f), swing = t > 0.9f ? Mathf.Cos(q * Mathf.PI) : 1f;      // from one side to the other; every second one is high
                    bool deep = (int)Mathf.Max(0f, Mathf.Floor(q)) % 2 == 0;
                    zl = (-20f + 58f * swing) * on; sl = (deep ? -44f : -104f) * on - 10f; el = -14f; pitch = (deep ? 24f : 4f) * on; roll = -14f * swing * on; saw = deep ? 50f : 84f; sawY = -26f * swing * on; nod = -10f;
                    if (f == 2) { sr = sl * 0.8f; er = -40f; zr = (-10f + 30f * swing) * on; } else { sr = (deep ? -110f : -50f) * on; zr = (20f - 58f * swing) * on; axe = 85f * on; }
                    hl = 12f * swing; hr = -12f * swing;
                    break;
                }
                case JSpray: { float k = Pulse(0.1f, 0.7f, 3.4f, 3.9f); pitch = 34f * k + 1.5f * k * Wave(47f); sl = -38f * k - 10f; el = -20f; sr = -50f * k; er = -34f; zr = f == 2 ? -26f * k : 10f; saw = 108f; kl = kr = 22f * k; hl = hr = -20f * k; lift = -0.06f * k; nod = -18f * k; break; }
                case JDrop:
                {
                    float crouch = Pulse(0.1f, 0.7f, 0.85f, 1f), air = Pulse(0.9f, 1.2f, 2f, 2.15f), land = Mathf.Clamp01((t - 2.12f) / 0.06f) * (1f - U(3f, 3.7f));
                    sl = -165f * air - 50f * land - 20f; sr = (f == 2 ? -150f : -165f) * air - 50f * land; zr = f == 2 ? -20f : 8f; el = er = -20f; pitch = 20f * crouch - 14f * air + 44f * land;
                    hl = hr = -46f * crouch - 60f * air - 44f * land; kl = kr = 74f * crouch + 90f * air + 64f * land; lift = -0.2f * crouch - 0.24f * land; saw = 60f + 40f * land;
                    break;
                }
                case JWobble:
                {
                    float a = 1f - 0.3f * Mathf.Clamp01(t / 9f);
                    roll = 13f * a * Wave(2.3f); pitch = 9f * a * Mathf.Sin(t * 1.7f + 1f); sl = -30f + 60f * Wave(5f); sr = -30f - 60f * Wave(5f); zl = -78f; zr = 78f; el = er = -14f; hl = 26f * Wave(2.3f); hr = -26f * Wave(2.3f);
                    kl = 24f * Mathf.Max(0f, Wave(2.3f)); kr = 24f * Mathf.Max(0f, -Wave(2.3f)); nod = 12f * Wave(3.1f); axe = 30f * Wave(4f);
                    break;
                }
                case JFelled:
                {
                    float k = Mathf.Clamp01(t / 1.45f), down = t < 1.45f ? k * k * k : 1f - U(7.2f, 8.6f), hop = t > 1.45f && t < 2.2f ? Mathf.Sin((t - 1.45f) / 0.75f * Mathf.PI) * 0.08f : 0f, legs = t > 1.45f && t < 7f ? 20f * Wave(3f) : 0f;
                    pitch = 87f * down; lift = 0.2f * down + hop; sl = -150f * down; sr = -162f * down; zl = -30f * down; zr = 26f * down; axe = 86f * down; el = er = -12f; hl = 6f; hr = -6f; kl = Mathf.Max(0f, legs); kr = Mathf.Max(0f, -legs); nod = 12f * down;
                    break;
                }
                case JBurn:
                {
                    float run = Pulse(0.6f, 1f, 5.8f, 6.3f), knee = Pulse(5.9f, 6.5f, 7f, 7.4f), down = Mathf.Clamp01((t - 6.9f) / 0.5f);
                    down *= down;
                    sl = -120f * run + 50f * run * Wave(17f) - 40f * knee; sr = -120f * run - 50f * run * Wave(15f) - 40f * knee; zl = -34f * run; zr = 34f * run; el = er = -40f * run - 60f * knee; pitch = 10f * run + 12f * knee * (1f - down) + 87f * down;
                    nod = -26f * run + 20f * knee; hl = hl * run - 20f * knee * (1f - down); hr = hr * run - 20f * knee * (1f - down); kl = kr = 96f * knee * (1f - down) + 12f * run; lift = -0.42f * knee * (1f - down) + 0.22f * down; roll = 7f * run * Wave(9f);
                    if (down > 0.5f) { sl = -150f; sr = -165f; zl = -24f; zr = 20f; el = er = -14f; axe = 86f; saw = 88f; }
                    break;
                }
                case JInferno:
                {
                    float down = 1f - U(0.6f, 2f), k = Pulse(2f, 2.5f, 4.9f, 5.4f), shiver = k * 2.4f * Wave(37f);
                    pitch = 87f * down - 18f * k + shiver; lift = 0.2f * down; axe = 86f * down; saw = 62f + 26f * down; sl = -150f * down - 60f * k; sr = -165f * down - 60f * k; zl = -24f * down - 64f * k; zr = 20f * down + 64f * k; el = er = -30f * k - 14f; nod = -34f * k + shiver;
                    if (t > 5.4f) { sl = -100f; el = -20f; sr = -150f; er = -20f; zr = 26f; zl = -26f; saw = 40f; }
                    break;
                }
                case JCross:
                {
                    float k = Pulse(0.7f, 1f, 6.2f, 6.8f);
                    sr = -160f * Pulse(0f, 0.5f, 0.68f, 0.8f) - 60f * k; zr = 50f * k; er = -10f; sl = -60f * k - 20f + 26f * Wave(5f) * k; el = -26f; zl = (-10f + 34f * Wave(3.3f)) * k; pitch = 12f * k; saw = 60f; sawY = 26f * Wave(3.3f) * k;
                    break;
                }
                case JWaves:
                {
                    float q = Mathf.Max(t - 0.1f, 0f) % 1.05f / 1.05f, up = t < 3.6f && q < 0.8f ? Sm(q / 0.6f) : 0f, down = t < 3.6f ? Mathf.Clamp01((q - 0.8f) / 0.1f) : 0f;
                    sl = -140f * up - 50f * down - 20f; sr = -150f * up - 50f * down - 20f; el = er = -26f; pitch = -12f * up + 36f * down; zr = 14f; zl = -10f; kl = kr = 24f * down; saw = 60f + 40f * down;
                    break;
                }
                case JRain:
                {
                    float up = t < 0.85f ? U(0f, 0.7f) : 0f, down = Mathf.Clamp01((t - 0.82f) / 0.08f) * (1f - U(1.3f, 1.8f)), k = Pulse(1.5f, 1.9f, 3.6f, 4.2f);
                    hr = -80f * up; kr = 80f * up; pitch = -8f * up + 14f * down - 10f * k; sl = -120f * k - 20f; sr = -150f * k - 20f; zl = -34f * k; zr = 34f * k; nod = -30f * k;
                    break;
                }
                case JCrushed:
                {
                    float down = Mathf.Clamp01(t / 0.3f) * (health[0] >= JkNeed ? 1f : 1f - U(3f, 4.3f));
                    pitch = 87f * down; lift = 0.2f * down; axe = 86f * down; saw = 62f + 26f * down; sl = -150f * down; sr = -165f * down; zl = -24f * down; zr = 20f * down; kl = 16f * Mathf.Max(0f, Wave(5f)) * down; kr = 16f * Mathf.Max(0f, -Wave(5f)) * down; nod = 10f * down;
                    break;
                }
            }
            Turn('x', axe, 0f, 0f);
            Turn('s', saw, sawY, 0f);
        }

        /// <summary>For the host's button: on to the next part of the fight.</summary>
        private static void JackWeaken()
        {
            int f = JkPhase;
            if (f == 1) { health[Core] = Most(Core) / 2; health[0] = health[1] = 0; lastAct = JFelled; act = -1; }
            else if (f == 2) { health[0] = health[1] = health[2] = 0; health[Core] = 1; }
            else { health[0] = JkNeed - 1; health[Core] = Most(Core) / JkNeed; }
            SendState(true);
        }
    }
}
