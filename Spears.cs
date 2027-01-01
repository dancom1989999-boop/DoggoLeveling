// Thunder spears: bought once with coins. They hang at your hips, next to the boxes of the blades, three on each side. Press the grip with
// a hand at them: that hand takes one, and it hangs in a frame under its handle. Your blades stay. Press the grip of that hand twice: its spear flies to where
// the game's own reticle of that hand is and sticks where it hits, with a cord to your hand. It explodes when you pull that hand back, also
// while it still flies, and at the end of its cord (110 metres, more when bought). Only what is close to a nape is hurt.
// For the next one you reach to your hip again. When a refill station fills your gas and blades, the spears of that side come with them, and when you die all six.
// Everyone with DoggoLeveling sees the spears of others.
//
// Doggo Extras has thunder spears and a blade throw too, but never tells the others about them. When both mods are on one
// PC, this file watches what Doggo Extras fires there and passes it on. It only looks; it changes nothing in that mod.
using System;
using System.Collections.Generic;
using System.Reflection;
using AoQShared;
using BepInEx.Configuration;
using HarmonyLib;
using Photon.Pun;
using Prefabs.WarhammerTitan.Scripts;
using UnityEngine;
using Object = UnityEngine.Object;
using PunPlayer = Photon.Realtime.Player;
using Raw = OVRInput.RawButton;

namespace DoggoLeveling
{
    internal static class Spears
    {
        internal const int Cost = Worth.Spears;
        private const float Speed = 90f, Shown = 8f, Reload = 2.5f, Twice = 0.35f /* two presses of the grip */, Reach = 0.22f /* a hand at the spears on the hip */, Flies = 20f, Lasts = 40f, Under = 0.135f, Deep = 0.42f /* from its middle to what it sticks in: the rest of it is inside */;
        private const float Pull = 1.5f;                  // metres a second your hand has to go back
        internal const int Most = 3, RangeCost = 2000, RangeLevels = 5;
        private const int BossDamage = 600, Force = 600, Sees = ~0xC804;     // Sees: the layers the game's reticle stops at. Not 2 (zones nobody sees), 11, 14 (me) and 15

        internal static ConfigEntry<bool> On;
        internal static bool Owned => Progress.Get("own_spear") == 1;
        /// <summary>How long the cord is: there it explodes by itself.</summary>
        internal static int RangeLevel => Mathf.Clamp(Progress.Get("spear_range"), 0, RangeLevels);
        internal static int Range => 110 + 10 * RangeLevel;
        internal static void BuyRange()
        {
            if (!Owned || RangeLevel >= RangeLevels || !Progress.Spend(RangeCost)) return;
            Progress.Put("spear_range", RangeLevel + 1);
            Plugin.Say($"A longer cord: your thunder spears fly {Range} metres now");
        }
        /// <summary>How many spears are left on a side: 0 is the left one.</summary>
        internal static int Left(int k) => count[k];
        internal static bool Has(int k) => on[k];
        /// <summary>I have them on: a frame under each handle.</summary>
        internal static bool Out => on[0] || on[1];
        private static readonly bool[] on = new bool[2];   // a spear hangs under the handle of this hand
        private static bool wears;                        // one of my hands has one, or one of mine is on its way

        private sealed class Spear
        {
            public GameObject Go, Line; public Vector3 Vel, At; public Quaternion Turn; public float Until, Since, Gone; public bool Stuck, Armed, Falls;
            public Transform To; public Collider In; public bool Held;        // in something that moves: At and Turn are then as that sees them
            public Vector3 Where => Go.transform.position;
        }
        private sealed class Rack { public GameObject Frame, Full; }

        private static readonly Spear[] mine = new Spear[2];
        private static readonly Rack[] racks = { new Rack(), new Rack() };
        private static readonly float[] next = new float[2], pressed = { -9f, -9f }, shift = { -1f, -1f };
        private static readonly int[] count = { Most, Most };
        private static readonly GameObject[] hips = new GameObject[2 * Most];
        private static bool wasDead;
        private static readonly Vector3[] last = new Vector3[2], speed = new Vector3[2];
        private static readonly bool[] full = { true, true };
        private static float nextTell;
        private static GameObject reticle;                // the game had it off, and I switched it on

        private static readonly Dictionary<int, Spear> flying = new Dictionary<int, Spear>();      // of the others: actor * 2 + hand
        private sealed class Other { public NetworkCosmetics Look; public NetworkAssign Body; public int Count = Most + Most * 4; public bool Wears; public readonly Rack[] Racks = { new Rack(), new Rack() }; public readonly GameObject[] Hips = new GameObject[2 * Most]; }
        private static readonly Dictionary<int, Other> others = new Dictionary<int, Other>();
        private static readonly List<int> gone = new List<int>();
        private static float nextLook;

        private static bool looked;
        private static FieldInfo fSpear, fVel, fBlade, fFrom, fDir, fBooms;
        private static GameObject spear, blade;
        
        internal static void Init()
        {
            On = Plugin.Cfg.Bind("Thunder spears", "Enabled", true, "Use the thunder spears once you own them.");
            Camera.onPreCull += LastMoment;
            Camera.onPreCull += QuestMenu.LastMoment;
        }

        internal static void Patch(Harmony h)
        {
            foreach (var t in new[] { "LeftSword", "RightSword", "NetworkLeftSword", "NetworkRightSword" })
                Safe.Patch(h, Safe.Method(Safe.Type(t), "GasRestocked"), postfix: Safe.Hook(typeof(Spears), nameof(Restocked)));
        }

        internal static void Buy()
        {
            if (Owned || !Progress.Spend(Cost)) return;
            Progress.Unlock("own_spear");
            Plugin.Say("The thunder spears are yours! They hang at your hips: press the grip with a hand at them to take one");
        }

        internal static void Clear()
        {
            flying.Clear(); others.Clear(); spear = blade = null;
            for (int k = 0; k < 2; k++) { mine[k] = null; racks[k].Frame = racks[k].Full = null; next[k] = 0f; full[k] = true; on[k] = false; count[k] = Most; shift[k] = -1f; pressed[k] = -9f; }
            for (int i = 0; i < hips.Length; i++) hips[i] = null;
            wears = false; reticle = null;
        }
        /// <summary>Other graphics: they are built again.</summary>
        internal static void Rebuild() { foreach (var r in racks) Empty(r); for (int i = 0; i < hips.Length; i++) Empty(ref hips[i]); foreach (var o in others.Values) { foreach (var r in o.Racks) Empty(r); for (int i = 0; i < o.Hips.Length; i++) Empty(ref o.Hips[i]); } }

        internal static void Tick()
        {
            float dt = Time.deltaTime;
            Mine(dt);
            Theirs(dt);
            if (PhotonNetwork.InRoom && Link.ExtrasHere) Watch();
        }
        /// <summary>After everything has moved: what is stuck in a limb goes along with it, and the cords start at the hands. What hangs under a handle is a part of the hand and needs nothing.</summary>
        internal static void Late()
        {
            var pm = PlayerManager.instance;
            for (int k = 0; k < 2; k++)
            {
                var hand = pm == null ? null : k == 0 ? pm.leftHandAnchor : pm.rightHandAnchor;
                if (mine[k] == null || mine[k].Go == null || hand == null) continue;
                Follow(mine[k]);
                Rope(mine[k], Drum(hand.position + hand.rotation * Wear.GripAt + hand.rotation * Wear.Grip * Vector3.down * Shift(k), hand.rotation * Wear.Grip));
            }
            foreach (var kv in flying)
            {
                if (kv.Value.Go == null) continue;
                Follow(kv.Value);
                if (others.TryGetValue(kv.Key / 2, out var o) && Handle(o, kv.Key % 2, out var at, out var turn)) Rope(kv.Value, Drum(at, turn)); else Empty(ref kv.Value.Line);
            }
        }
        private static int lastDone;
        /// <summary>The game takes the newest place of the hands just before the picture: the cords once more then.</summary>
        private static void LastMoment(Camera c)
        {
            if (lastDone == Time.frameCount) return;
            lastDone = Time.frameCount;
            if (mine[0] == null && mine[1] == null && flying.Count == 0) return;
            try { Late(); } catch (Exception e) { Safe.WarnOnce("spears3", "spears: " + e); }
        }
        internal static void SlowTick() { if (!PhotonNetwork.InRoom) return; Link.Publish("dgSpear", wears ? 1 : 0); if (Owned && On.Value) Link.Publish("dgSpearN", count[0] + count[1] * 4 + (on[0] ? 16 : 0) + (on[1] ? 32 : 0) + (mine[0] != null ? 64 : 0) + (mine[1] != null ? 128 : 0) + 256); }      // 256: the hands are told one by one

        // ---- mine ----

        private static void Mine(float dt)
        {
            var pm = PlayerManager.instance;
            Transform l = pm != null ? pm.leftHandAnchor : null, r = pm != null ? pm.rightHandAnchor : null, eye = pm != null && pm.centerEyeAnchor != null ? pm.centerEyeAnchor.transform : null;
            if (l == null || r == null || eye == null) return;
            bool dead = StaticVariables.killed || StaticVariables.grabbed, menu = Menus.Open || QuestMenu.Points;
            for (int k = 0; k < 2; k++)
            {
                var hand = k == 0 ? l : r;
                var from = hand.position - eye.position;
                var v = dt > 0.001f ? (from - last[k]) / dt : Vector3.zero;
                last[k] = from;
                speed[k] = Vector3.Lerp(speed[k], v.magnitude > 14f ? Vector3.zero : v, 0.5f);       // that fast: I was turned or put somewhere else
            }
            bool can = Owned && On.Value && !Link.Locked && !StaticVariables.killed && (!Gym.Inside || Dungeon.Fight && Arms.Mine == Arms.Blades);
            if (!can) for (int k = 0; k < 2; k++) if (on[k]) { on[k] = false; count[k] = Mathf.Min(Most, count[k] + 1); }       // back to the hip
            bool worn = wears;
            wears = on[0] || on[1] || mine[0] != null || mine[1] != null;
            if (worn != wears) SlowTick();
            Reticles(pm, wears && !dead && !menu && !(pm.menu != null && pm.menu.activeSelf));
            Hips(pm, eye, can);
            if (StaticVariables.killed && !wasDead) { count[0] = count[1] = Most; on[0] = on[1] = false; SlowTick(); }      // dead: all six are there again
            wasDead = StaticVariables.killed;
            for (int k = 0; k < 2; k++)
            {
                var hand = k == 0 ? l : r;
                bool here = k == 0 || pm.rightSword == null || pm.rightSword.activeInHierarchy;      // the right one is away while the flare gun is out
                var turn = hand.rotation * Wear.Grip; var grip = hand.position + hand.rotation * Wear.GripAt + turn * Vector3.down * Shift(k);      // where the handle is and where its blade would point: the frame hangs at its lower end
                Rack_(racks[k], here && (on[k] || mine[k] != null), on[k], grip, turn, hand);
                if (here && on[k] && racks[k].Full != null) racks[k].Full.transform.rotation = Quaternion.LookRotation(Aim(hand, Seat(grip, turn)), turn * Vector3.up);      // it points at where the reticle of this hand is: there it will fly
                if (can && !dead && !menu && OVRInput.GetDown(k == 0 ? Raw.LHandTrigger : Raw.RHandTrigger))
                {
                    int hip = AtHip(hand.position);
                    if (hip >= 0) { pressed[k] = -9f; Take(k, hip); }                                       // at the spears on a hip: take one, or hang it back
                    else if (on[k] && here && Time.time - pressed[k] < Twice) { pressed[k] = -9f; Fire(k, grip, turn, hand); }
                    else pressed[k] = Time.time;
                }
                if (mine[k] != null) MySpear(k, grip, turn, dt);
            }
        }

        // ---- at the hips, and the stations ----

        private static readonly Vector3[] hipAt = new Vector3[2], hipWay = new Vector3[2];
        /// <summary>Where the spears of a side hang: beside the box of its blades, pointing forward and a bit down. Without that box: under the head.</summary>
        private static bool HipPlace(GameObject mine_, GameObject other, Vector3 head, Vector3 looks, int k, out Vector3 at, out Quaternion turn, out Transform on)
        {
            Vector3 flat = looks; flat.y = 0f;
            if (flat.sqrMagnitude < 0.01f) flat = Vector3.forward;
            flat.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, flat) * (k == 0 ? -1f : 1f);
            on = null;
            if (mine_ != null && other != null && mine_.activeInHierarchy && Hip(mine_.transform.position, head) && Hip(other.transform.position, head))
            {
                Vector3 across = mine_.transform.position - other.transform.position; across.y = 0f;
                if (across.sqrMagnitude > 0.0004f) { side = across.normalized; flat = Vector3.Cross(side, Vector3.up) * (k == 0 ? -1f : 1f); }
                at = mine_.transform.position + side * 0.1f; on = mine_.transform;
            }
            else at = head + Vector3.down * 0.72f + side * 0.3f - flat * 0.05f;
            turn = Quaternion.LookRotation((flat + Vector3.down * 0.3f).normalized, Vector3.up);
            at -= turn * Vector3.forward * 0.12f;                     // most of it is behind you
            return true;
        }
        /// <summary>That is where a hip can be: under the head, and not far from it.</summary>
        private static bool Hip(Vector3 p, Vector3 head) { float down = head.y - p.y; p.y = head.y; return down > 0.3f && down < 1.3f && (p - head).sqrMagnitude < 0.36f; }
        private static void Hips(PlayerManager pm, Transform eye, bool can)
        {
            for (int k = 0; k < 2; k++)
            {
                int shown = can ? count[k] : 0;
                HipPlace(k == 0 ? pm.leftHolder : pm.rightHolder, k == 0 ? pm.rightHolder : pm.leftHolder, eye.position, eye.forward, k, out var at, out var turn, out var on);
                hipAt[k] = at; hipWay[k] = turn * Vector3.forward;
                for (int i = 0; i < Most; i++)
                    if (i < shown) Show(ref hips[k * Most + i], "tspear", at + turn * new Vector3(0f, 0.045f - 0.09f * i, 0f), turn, on); else Empty(ref hips[k * Most + i]);
            }
        }
        /// <summary>At the spears of which hip a hand is: 0 the left one, -1 at none.</summary>
        private static int AtHip(Vector3 hand)
        {
            int best = -1; float near = Reach;
            for (int k = 0; k < 2; k++)
            {
                float along = Mathf.Clamp(Vector3.Dot(hand - hipAt[k], hipWay[k]), -0.55f, 0.6f), d = Vector3.Distance(hand, hipAt[k] + hipWay[k] * along);
                if (d < near) { near = d; best = k; }
            }
            return best;
        }
        /// <summary>A hand at a hip: it takes a spear from there, or hangs the one it has back.</summary>
        private static void Take(int k, int hip)
        {
            if (on[k])
            {
                if (count[hip] >= Most) hip = 1 - hip;
                if (count[hip] >= Most) return;
                on[k] = false; count[hip]++;
                Sfx.Me("reload", 0.5f, 1f);
            }
            else if (mine[k] != null) { if (Time.time > nextTell) { nextTell = Time.time + 5f; Plugin.Show("This hand still has a spear on its cord. Pull it back first"); } return; }
            else if (count[hip] <= 0) { if (Time.time > nextTell) { nextTell = Time.time + 5f; Plugin.Show("No spears left on this side. Go to a refill station"); } return; }
            else { on[k] = true; count[hip]--; Sfx.Me("reload", 0.5f, 0.8f); }
            Bits.Buzz(k == 0, 0.7f, 0.12f);
            SlowTick();
        }
        /// <summary>The game has just filled the gas and the blades of this hand at a refill station: the spears of that side come with them.</summary>
        private static void Restocked(Component __instance)
        {
            try
            {
                if (!Owned || !On.Value) return;
                var pm = PlayerManager.instance;
                if (pm == null || __instance == null || pm.player == null || !__instance.transform.IsChildOf(pm.player.transform.root) && !(pm.networkPlayer != null && __instance.transform.IsChildOf(pm.networkPlayer.transform.root))) return;      // mine, not another player's
                RefillSide(__instance.GetType().Name.Contains("Left") ? 0 : 1);
            }
            catch (Exception e) { Safe.WarnOnce("spears4", "spears: " + e); }
        }
        private static void RefillSide(int k)
        {
            if (count[k] >= Most) return;
            count[k] = Most;
            Sfx.Me("reload", 0.6f, 0.9f);
            Bits.Buzz(k == 0, 0.6f, 0.12f);
            Plugin.Show(count[0] == Most && count[1] == Most ? "Thunder spears: 3 on each side again" : "Thunder spears: 3 on this side again");
            SlowTick();
        }
        internal static void Refill() { RefillSide(0); RefillSide(1); }

        /// <summary>How far under the grip the frame hangs: at the lowest point of the handle that one sees. The frame begins 2.6 cm under the middle of the grip by itself.</summary>
        private static float Shift(int k)
        {
            if (shift[k] >= 0f) return shift[k];
            var pm = PlayerManager.instance;
            var handle = pm == null ? null : k == 0 ? pm.leftSwordHandle : pm.rightSwordHandle;
            var hand = pm == null ? null : k == 0 ? pm.leftHandAnchor : pm.rightHandAnchor;
            if (handle == null || hand == null) return 0.03f;
            float low = 0f; bool any = false;
            var turn = hand.rotation * Wear.Grip; var grip = hand.position + hand.rotation * Wear.GripAt;
            foreach (var mf in handle.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null || mf.GetComponent<MeshRenderer>() == null || !mf.GetComponent<MeshRenderer>().enabled || mf.name.StartsWith("DoggoLeveling", StringComparison.Ordinal)) continue;
                var b = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var p = mf.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f)));
                    var q = Quaternion.Inverse(turn) * (p - grip);
                    if (Mathf.Abs(q.z) < 0.12f && Mathf.Abs(q.x) < 0.08f) { low = any ? Mathf.Min(low, q.y) : q.y; any = true; }      // only what is around the grip, not the blade's end
                }
            }
            return shift[k] = any ? Mathf.Clamp(-low - 0.026f, 0f, 0.12f) : 0.03f;
        }

        private static readonly FieldInfo fHook = Safe.Field(typeof(global::GrapplingHook), "leftReticle");
        /// <summary>The spears go where the game's reticles are, so those are there while I wear them, also when they are switched off in the game's options. Afterwards they are off again.</summary>
        private static void Reticles(PlayerManager pm, bool want)
        {
            if (!want) { if (reticle != null) reticle.SetActive(false); reticle = null; return; }
            var gh = pm.player != null ? pm.player.GetComponent<global::GrapplingHook>() : null;
            var one = gh != null && fHook != null ? fHook.GetValue(gh) as Component : null;
            var both = one != null && one.transform.parent != null ? one.transform.parent.gameObject : null;
            if (both != null && !both.activeSelf) { reticle = both; both.SetActive(true); }
        }

        /// <summary>on: what it is a part of from then on, so that it moves with it in the same moment, however fast that is.</summary>
        private static void Show(ref GameObject g, string model, Vector3 at, Quaternion turn, Transform on = null)
        {
            if (g == null) { g = Bits.Thing(model); if (g != null) g.name = "DoggoLeveling_" + model; }
            if (g == null) return;
            if (on != null && g.transform.parent != on) g.transform.SetParent(on, true);
            g.transform.SetPositionAndRotation(at, turn);
        }
        private static void Empty(ref GameObject g) { if (g != null) Object.Destroy(g); g = null; }
        private static void Empty(Rack r) { Empty(ref r.Frame); Empty(ref r.Full); }
        private static Vector3 Seat(Vector3 hand, Quaternion turn) => hand + turn * new Vector3(0f, -Under, 0f);      // its middle is right under the middle of the grip
        private static Vector3 Drum(Vector3 hand, Quaternion turn) => hand + turn * new Vector3(0f, -0.105f, -0.19f);
        private static void Rack_(Rack r, bool here, bool loaded, Vector3 hand, Quaternion turn, Transform on)
        {
            if (here) Show(ref r.Frame, "track", hand, turn, on); else Empty(ref r.Frame);
            if (here && loaded) Show(ref r.Full, "tspear", Seat(hand, turn), turn, on); else Empty(ref r.Full);
        }

        /// <summary>Which way it has to fly from its frame to come to where the reticle of this hand is: the reticle lies on a straight line out of the hand, on the first thing there.</summary>
        private static Vector3 Aim(Transform hand, Vector3 tube)
        {
            Vector3 from = hand.position, way = hand.forward;
            var to = Hits(from, way * 500f, 0f, out var at, out _, out _) ? at : from + way * 200f;
            return Vector3.Dot(to - tube, way) > 1.5f ? (to - tube).normalized : way;
        }

        private static void Fire(int k, Vector3 hand, Quaternion turn, Transform anchor)
        {
            FairPlay.Shot("a thunder spear");
            if (FairPlay.Counts || !FairPlay.Whole) return;              // it only flies when its kills don't count
            var s = mine[k] = new Spear { Vel = Aim(anchor, Seat(hand, turn)) * Speed, Until = Time.time + Flies, Since = Time.time };
            on[k] = false;
            Show(ref s.Go, "tspear", Seat(hand, turn), Quaternion.LookRotation(s.Vel));
            if (s.Go == null) { mine[k] = null; return; }
            Leaves(s.Where, s.Vel);
            Bits.Buzz(k == 0, 1f, 0.12f);
            Link.SendOwn("spear", s.Where, s.Vel, k);
            SlowTick();
        }

        private static void Leaves(Vector3 at, Vector3 vel)
        {
            Sfx.Play("launch", at, 0.7f, 14f, 1.3f);
            for (int i = 0; i < 5; i++) Air.Smoke(at, vel * (0.02f + 0.03f * i) + UnityEngine.Random.insideUnitSphere, 0.5f, 0.6f, new Color32(0xE4, 0xE0, 0xD8, 0xA0));
        }

        private static void Lose(int k)
        {
            var s = mine[k]; if (s == null) return;
            Empty(ref s.Go); Empty(ref s.Line); mine[k] = null; SlowTick();
        }

        private static void MySpear(int k, Vector3 hand, Quaternion turn, float dt)
        {
            var s = mine[k];
            if (s.Go == null || Link.Locked || StaticVariables.killed || s.Stuck && Time.time > s.Until) { Lose(k); Link.SendOwn("spearhit", Vector3.zero, 0f, k); return; }
            if (s.Stuck && Loose(s)) Fall(s);
            if (!s.Stuck)
            {
                if (Time.time > s.Until || s.Gone >= Range) { Explode(k); return; }          // the cord is at its end
                if (!s.Falls && Pulled(k, s, hand, turn)) { Explode(k); return; }           // pulled back while it still flies
                if (!Fly(s, dt, out Vector3 at, out bool titan, out Transform to)) return;
                if (s.Falls) { s.Go.transform.position = at; Explode(k); return; }
                Stick(s, at, to, Lasts);
                Lands(at, titan);
                Bits.Buzz(k == 0, 0.6f, 0.08f);
                Link.SendOwn("spearstuck", s.Where, k, titan);
                return;
            }
            Follow(s);
            if (Pulled(k, s, hand, turn)) Explode(k);
        }
        /// <summary>Your hand goes back fast, away from the spear: that sets it off. From the moment it has left the handle.</summary>
        private static bool Pulled(int k, Spear s, Vector3 hand, Quaternion turn)
        {
            Vector3 there = (s.Where - hand).normalized;
            float back = Mathf.Max(-Vector3.Dot(speed[k], there), -Vector3.Dot(speed[k], turn * Vector3.forward));
            if (Time.time - s.Since > 0.2f && back < 0.6f) s.Armed = true;               // a hand that still moves from the shot is not the pull
            return s.Armed && back > Pull && !StaticVariables.grabbed;
        }

        private static void Explode(int k)
        {
            var at = mine[k].Where;
            Lose(k);
            Bang(at, Shown);
            Bits.Buzz(k == 0, 1f, 0.25f);
            Link.SendOwn("spearhit", at, Shown, k);
            Blast(at);
        }

        /// <summary>One frame of its way, straight on, or down when it has come loose. true: it hits something.</summary>
        private static bool Fly(Spear s, float dt, out Vector3 at, out bool titan, out Transform to)
        {
            if (s.Falls) s.Vel += Vector3.down * 9.81f * dt;
            Vector3 from = s.Where, way = s.Vel * dt;
            if (Hits(from, way, Mathf.Min(s.Gone, 1f), out at, out titan, out to)) return true;
            s.Gone += way.magnitude;
            s.Go.transform.SetPositionAndRotation(from + way, s.Falls ? s.Go.transform.rotation : Quaternion.LookRotation(s.Vel));
            if (!s.Falls) Trail(s, dt);
            return false;
        }
        /// <summary>What it was in is not there any more.</summary>
        private static bool Loose(Spear s) => s.Held && (s.To == null || !s.To.gameObject.activeInHierarchy || !ReferenceEquals(s.In, null) && (s.In == null || !s.In.enabled));
        private static void Fall(Spear s) { s.Stuck = s.Held = s.Armed = false; s.Falls = true; s.To = null; s.In = null; s.Vel = Vector3.down * 0.5f; s.Gone = 0f; s.Until = Time.time + Flies; Surface(s); }
        /// <summary>A boss that goes takes it along into the ground: then it comes loose down there, with nothing below it, and has to be on the ground.</summary>
        private static void Surface(Spear s)
        {
            if (Hits(s.Where, Vector3.down * 400f, 0f, out _, out _, out _) || !Hits(s.Where + Vector3.up * 80f, Vector3.down * 80f, 0f, out var at, out _, out _)) return;
            s.Go.transform.position = at + Vector3.up * 0.3f;
        }

        /// <summary>The point is in it, and it goes along when that moves.</summary>
        private static void Stick(Spear s, Vector3 at, Transform to, float lasts)
        {
            var turn = s.Vel.sqrMagnitude > 0.01f ? Quaternion.LookRotation(s.Vel) : s.Go.transform.rotation;
            s.Stuck = true; s.Until = Time.time + lasts;
            s.Go.transform.SetPositionAndRotation(at - turn * Vector3.forward * Deep, turn);
            s.To = to; s.Held = to != null; s.In = s.Held ? to.GetComponent<Collider>() : null;
            if (!s.Held) return;
            s.At = to.InverseTransformPoint(s.Where); s.Turn = Quaternion.Inverse(to.rotation) * turn;
        }
        private static void Follow(Spear s) { if (s.Stuck && s.To != null) s.Go.transform.SetPositionAndRotation(s.To.TransformPoint(s.At), s.To.rotation * s.Turn); }
        private static void Trail(Spear s, float dt)
        {
            if (s.Gone < 2f) return;
            if (UnityEngine.Random.value < dt * 60f) Air.Smoke(s.Where - s.Vel.normalized * 0.7f, s.Vel * 0.02f, 0.45f, 0.7f, new Color32(0xDC, 0xD8, 0xD0, 0x80));
        }
        private static void Lands(Vector3 at, bool titan) => Sfx.Play(titan ? "splat" : "tink", at, 0.9f, 16f, titan ? 0.7f : 0.6f);
        private const int Links = 8;
        /// <summary>The cord: it hangs a little between the hand and the spear, in eight pieces.</summary>
        private static void Rope(Spear s, Vector3 hand)
        {
            var end = s.Where - s.Go.transform.forward * 0.7f; var way = end - hand; float far = way.magnitude;
            if (far < 0.2f) { Empty(ref s.Line); return; }
            if (s.Line == null)
            {
                s.Line = new GameObject("DoggoLeveling_tcord");
                for (int i = 0; i < Links; i++) { var g = Bits.Thing("tcord"); if (g == null) { Empty(ref s.Line); return; } g.transform.SetParent(s.Line.transform, false); }
            }
            float sag = Mathf.Min(0.035f * far, 1.2f), thick = 1f + far * 0.02f;       // far away it would be too thin to see
            var from = hand;
            for (int i = 0; i < Links && i < s.Line.transform.childCount; i++)
            {
                float t = (i + 1f) / Links;
                var to = hand + way * t + Vector3.down * (sag * 4f * t * (1f - t));
                var piece = s.Line.transform.GetChild(i);
                piece.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
                piece.localScale = new Vector3(thick, thick, (to - from).magnitude);
                from = to;
            }
        }

        private static void Bang(Vector3 at, float wide)
        {
            Sfx.Play("blast", at, 1f, 45f, 1.15f);
            Air.Add(Air.Glow, true, at, Vector3.zero, 0.16f, wide * 1.4f, wide * 2.4f, 0f, 0f, 0f, new Color32(0xFF, 0xF6, 0xD8, 0xFF));
            int n = Detail.Much(12);
            for (int i = 0; i < n; i++)
            {
                var d = UnityEngine.Random.onUnitSphere;
                Air.Fire(at + d * wide * 0.12f, d * wide * UnityEngine.Random.Range(0.7f, 1.7f), wide * 0.2f, UnityEngine.Random.Range(0.35f, 0.7f));
                if (i % 2 == 0) Air.Smoke(at + d * wide * 0.2f, d * wide * 0.5f + Vector3.up * 1.2f, wide * 0.42f, UnityEngine.Random.Range(1.2f, 2f), new Color32(0x4A, 0x44, 0x40, 0xB0));
                Air.Add(Air.Star, true, at, d * wide * UnityEngine.Random.Range(1.5f, 3.5f), UnityEngine.Random.Range(0.4f, 0.9f), 0.12f, 0.02f, 5f, 0.6f, 9f, new Color32(0xFF, 0xC0, 0x60, 0xFF));
            }
        }

        /// <summary>What it hits first on this bit of the way, and is that a titan? back: so much of the way behind it is looked at again, for a limb that came to where it was.
        /// Only what one can see counts: not me, not the zones titans see and grab you with, nor those who are dead or gone.</summary>
        private static bool Hits(Vector3 from, Vector3 way, float back, out Vector3 at, out bool titan, out Transform to)
        {
            at = from;
            titan = false; to = null;
            if (way.sqrMagnitude < 1e-8f) return false;
            var pm = PlayerManager.instance;
            var me = pm != null && pm.player != null ? pm.player.transform.root : null;
            var dir = way.normalized;
            float first = float.MaxValue;
            Collider what = null;
            foreach (var h in Physics.RaycastAll(from - dir * back, dir, way.magnitude + back, Sees, QueryTriggerInteraction.Collide))
            {
                var c = h.collider;
                if (c == null || h.distance >= first || me != null && c.transform.IsChildOf(me)) continue;
                bool isTitan = IsTitan(c);
                if (c.isTrigger && !(isTitan && c.CompareTag("Enemy"))) continue;                  // his legs are triggers too, but those have the name of a part of him
                if (c is SphereCollider ball && ball.radius * c.transform.lossyScale.x > 6f) continue;       // around a place where titans come
                if (isTitan && (Titans.Ghostly(c) || Gone(c))) continue;
                first = h.distance; what = c;
                titan = isTitan; to = c.transform;
                at = h.point;
            }
            if (Dungeon.Touches(from, what != null ? at : from + way, out Vector3 there) || Rebels.Touches(from, what != null ? at : from + way, out there)) { at = there + dir * 0.35f; titan = true; to = null; return true; }      // these have nothing solid
            if (what is CapsuleCollider cap && Frost.Is(what)) at = Deeper(cap, at, dir);
            return what != null;
        }

        /// <summary>The bosses of this mod are solid in the shape of tubes, and their skin lies a bit further in: so far it goes on.</summary>
        private static Vector3 Deeper(CapsuleCollider c, Vector3 at, Vector3 dir)
        {
            var t = c.transform;
            Vector3 middle = t.position, up = t.TransformPoint(Vector3.up) - middle;
            float wide = c.radius * (t.TransformPoint(Vector3.right) - middle).magnitude, half = Mathf.Max(0f, c.height * 0.5f * up.magnitude - wide);
            up = up.normalized;
            var inside = middle + up * Mathf.Clamp(Vector3.Dot(at - middle, up), -half, half) - at;
            return at + inside.normalized * Mathf.Min(wide * 0.3f, 0.8f) + dir * Mathf.Min(wide * 0.3f, 0.4f);
        }

        /// <summary>A titan that is dead already.</summary>
        private static bool Gone(Collider c)
        {
            Component t = c.GetComponentInParent<TitanAI_Multi>();
            if (t == null) t = c.GetComponentInParent<CrawlerAIMulti>();
            if (t == null) t = c.GetComponentInParent<TitanAI>();
            if (t == null) t = c.GetComponentInParent<CrawlerAI>();
            return t != null && Plugin.Dead(t);
        }

        private static bool IsTitan(Collider c) =>
            c.GetComponentInParent<TitanAI_Multi>() != null || c.GetComponentInParent<TitanAI>() != null
            || c.GetComponentInParent<CrawlerAIMulti>() != null || c.GetComponentInParent<CrawlerAI>() != null
            || c.GetComponentInParent<WarhammerController>() != null || c.GetComponentInParent<NetworkArmouredTitanController>() != null
            || c.GetComponentInParent<FemaleControllerMulti>() != null || c.GetComponentInParent<NetworkEnemyController>() != null || Frost.Is(c);

        private static readonly FieldInfo fArmNape = Safe.Field(typeof(NetworkArmouredTitanController), "nape");

        /// <summary>Only what has its nape close to it is hurt.</summary>
        private static void Blast(Vector3 at)
        {
            if (Dungeon.Fight) { Dungeon.Thrown(at, 3.5f, 800, Dungeon.Stunned); return; }
            Frost.Speared(at, Force);
            Component one = null; float best = float.MaxValue;      // no blast that kills all around: only the one whose nape it is closest to, and it has to be right at it
            foreach (var t in Plugin.Alive())
            {
                var nape = Boomerang.Nape(t);
                var p = nape != null ? nape.position : t.transform.position + Vector3.up * t.transform.lossyScale.y;
                float d = Vector3.Distance(p, at);
                if (d < 0.5f + 0.06f * Mathf.Abs(p.y - t.transform.position.y) && d < best) { best = d; one = t; }
            }
            if (one != null && Plugin.Cut(one, "spear")) Progress.MostHits("best_spear", 1);
            foreach (var a in Lists.Of<NetworkArmouredTitanController>(1f))
            {
                var nape = Safe.Get<GameObject>(a, fArmNape);
                if (nape != null && Vector3.Distance(nape.transform.position, at) < 2.5f) a.NapeHit(BossDamage);
            }
            foreach (var w in Lists.Of<WarhammerController>(1f))          // she has no nape: anywhere on her
                if (Vector3.Distance(w.transform.position + Vector3.up * 6f, at) < 5f) w.DamageTaken(at, BossDamage, w.transform);
        }

        // ---- passing on ----

        private static void Watch()
        {
            if (!looked)
            {
                looked = true;
                var t = AccessTools.TypeByName("DoggoExtras.Moves");
                if (t != null)
                {
                    fSpear = AccessTools.Field(t, "spearGo"); fVel = AccessTools.Field(t, "spearVel");
                    fBlade = AccessTools.Field(t, "bladeGo"); fFrom = AccessTools.Field(t, "bladeFrom"); fDir = AccessTools.Field(t, "bladeDir");
                    fBooms = AccessTools.Field(t, "booms");
                }
            }
            if (fSpear != null && fVel != null)
            {
                var now = fSpear.GetValue(null) as GameObject;
                if (now != null && !ReferenceEquals(now, spear)) Link.SendOwn("spear", now.transform.position, (Vector3)fVel.GetValue(null), 1);
                else if (now == null && !ReferenceEquals(spear, null)) Landed();
                spear = now != null ? now : null;
            }
            if (fBlade != null && fFrom != null && fDir != null)
            {
                var now = fBlade.GetValue(null) as GameObject;
                if (now != null && !ReferenceEquals(now, blade)) Link.SendThrow((Vector3)fFrom.GetValue(null), (Vector3)fDir.GetValue(null));
                blade = now != null ? now : null;
            }
        }

        /// <summary>It is gone. If it hit something there is a new explosion.</summary>
        private static void Landed()
        {
            var booms = fBooms != null ? fBooms.GetValue(null) as List<KeyValuePair<GameObject, float>> : null;
            if (booms == null || booms.Count == 0) return;
            var last = booms[booms.Count - 1];
            if (last.Key != null && Time.time - last.Value < 0.2f) Link.SendOwn("spearhit", last.Key.transform.position, last.Key.transform.localScale.x / 2f);
        }

        // ---- other players' ----

        private static int Key(int actor, int hand) => actor * 2 + (hand == 0 ? 0 : 1);
        internal static void Fired(PunPlayer from, Vector3 at, Vector3 vel, int hand)
        {
            int key = Key(from.ActorNumber, hand);
            Remove(from.ActorNumber, hand);
            var s = new Spear { Vel = Vector3.ClampMagnitude(vel, 150f), Until = Time.time + Flies + 1f };
            if (s.Vel.sqrMagnitude < 0.01f) s.Vel = Vector3.forward;
            Show(ref s.Go, "tspear", at, Quaternion.LookRotation(s.Vel));
            if (s.Go == null) return;
            flying[key] = s;
            Leaves(at, s.Vel);
        }

        internal static void Stuck(int actor, Vector3 at, int hand, bool known, bool titan)
        {
            if (!flying.TryGetValue(Key(actor, hand), out var s) || s.Go == null || s.Stuck) return;
            Transform to = null;
            var tip = at + (known ? s.Vel.normalized * Deep : Vector3.zero);
            if (Hits(tip - s.Vel.normalized * 2f, s.Vel.normalized * 4f, 0f, out _, out bool his, out var part) && his == titan) to = part;      // the limb it is in, on my screen
            Stick(s, tip, to, known ? Lasts + 2f : 2f);       // an older version: it goes away by itself
            Lands(at, titan);
        }

        internal static void Exploded(int actor, Vector3 at, float size, int hand, bool see)
        {
            if (hand >= 0) Remove(actor, hand);
            if (see && size > 0f) Bang(at, Mathf.Clamp(size, 1f, 30f));
        }

        private static void Remove(int actor, int hand)
        {
            if (!flying.TryGetValue(Key(actor, hand), out var s)) return;
            Empty(ref s.Go); Empty(ref s.Line);
            flying.Remove(Key(actor, hand));
        }

        private static readonly FieldInfo fHandL = Safe.Field(typeof(NetworkCosmetics), "leftHandle"), fHandR = Safe.Field(typeof(NetworkCosmetics), "rightHandle");
        /// <summary>What moves with the handle of another player: the object his handle is in.</summary>
        private static Transform Holds(Other o, int k) { var h = o.Look != null ? Safe.Get<MeshRenderer>(o.Look, k == 1 ? fHandR : fHandL) : null; return h == null ? null : h.transform.parent != null ? h.transform.parent : h.transform; }
        private static bool Handle(Other o, int k, out Vector3 at, out Quaternion turn) { bool ok = Wear.Hand(o.Look, k == 1, out at, out turn); at += turn * Wear.GripAt; turn *= Wear.Grip; return ok; }

        // The owner's machine says where it ends.
        private static void Theirs(float dt)
        {
            if (Time.time > nextLook) { nextLook = Time.time + 0.5f; Look(); }
            foreach (var kv in others)
                for (int k = 0; k < 2; k++)
                {
                    var o = kv.Value;
                    Vector3 at = default, head = default; Quaternion turn = default;
                    bool each = (o.Count & 256) != 0, away = flying.ContainsKey(Key(kv.Key, k));      // each: from 1.99.1 on every hand is told by itself
                    bool full_ = each ? (o.Count >> (4 + k) & 1) != 0 : !away && (o.Count >> (k * 2) & 3) > 0;
                    bool here = (each ? full_ || away || (o.Count >> (6 + k) & 1) != 0 : o.Wears) && Handle(o, k, out at, out turn);
                    if (here) Rack_(o.Racks[k], true, full_, at, turn, Holds(o, k)); else Empty(o.Racks[k]);
                    int shown = Mathf.Min(Most, o.Count >> (k * 2) & 3) - (!each && here && full_ ? 1 : 0);
                    bool hip = o.Body != null && Link.Head(o.Body, out head);
                    if (hip) HipPlace(k == 0 ? o.Body.leftHolder : o.Body.rightHolder, k == 0 ? o.Body.rightHolder : o.Body.leftHolder, head, o.Body.transform.forward, k, out at, out turn, out _);
                    for (int i = 0; i < Most; i++)
                        if (hip && i < shown) Show(ref o.Hips[k * Most + i], "tspear", at + turn * new Vector3(0f, 0.045f - 0.09f * i, 0f), turn); else Empty(ref o.Hips[k * Most + i]);
                }
            if (flying.Count == 0) return;
            gone.Clear();
            foreach (var kv in flying)
            {
                var s = kv.Value;
                if (s.Go == null || Time.time > s.Until) { gone.Add(kv.Key); continue; }
                if (s.Stuck && Loose(s)) Fall(s);
                if (s.Stuck) continue;
                if (s.Falls) { if (Fly(s, dt, out var at, out _, out _)) { s.Go.transform.position = at; s.Falls = false; s.Stuck = true; s.Until = Time.time + 2f; } }      // his own game says when it explodes
                else { s.Gone += s.Vel.magnitude * dt; s.Go.transform.SetPositionAndRotation(s.Where + s.Vel * dt, Quaternion.LookRotation(s.Vel)); Trail(s, dt); }
            }
            foreach (var a in gone) Remove(a / 2, a % 2);
        }

        /// <summary>Who of the others wears them.</summary>
        private static void Look()
        {
            gone.Clear();
            foreach (var a in others.Keys) gone.Add(a);
            if (PhotonNetwork.InRoom && Link.Is(Link.See))
                foreach (var nc in Lists.Of<NetworkCosmetics>(2f))
                {
                    if (nc.photonView == null || nc.photonView.IsMine) continue;
                    var who = PhotonNetwork.CurrentRoom.GetPlayer(nc.photonView.OwnerActorNr);
                    if (who == null || !(who.CustomProperties?["dgSpear"] is int on)) continue;
                    bool counts = who.CustomProperties["dgSpearN"] is int;               // an older version tells no numbers: then only while they are on
                    if (on != 1 && !counts) continue;
                    gone.Remove(who.ActorNumber);
                    if (!others.TryGetValue(who.ActorNumber, out var o)) others[who.ActorNumber] = o = new Other();
                    if (o.Look != nc) o.Look = nc;
                    o.Wears = on == 1; o.Count = counts ? (int)who.CustomProperties["dgSpearN"] : 5;       // an older version: one on each handle, none at the hips
                    if (o.Body == null) foreach (var na in Games.People()) if (na != null && na.photonView != null && na.photonView.OwnerActorNr == who.ActorNumber) o.Body = na;
                }
            foreach (var a in gone)
            {
                var o = others[a];
                foreach (var r in o.Racks) Empty(r);
                for (int i = 0; i < o.Hips.Length; i++) Empty(ref o.Hips[i]);
                others.Remove(a);
            }
        }
    }
}
