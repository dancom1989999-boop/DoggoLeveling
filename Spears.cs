// Thunder spears: bought once with coins. Press a thumbstick in and hold the grip for two seconds: the blades come off, and under
// each handle hangs a frame with a spear. Jolt your arm forward and press B (right) or Y (left): it flies to where the game's own reticle
// of that hand is and sticks where it hits, with a cord to your hand. It explodes when you pull that hand back, and only what is close to a
// nape is hurt. One that hits nothing flies on for 15 seconds and explodes by itself.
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
        private const float Speed = 90f, Shown = 8f, Reload = 2.5f, Hold = 2f, Flies = 15f, Lasts = 40f, Under = 0.135f, Deep = 0.42f /* from its middle to what it sticks in: the rest of it is inside */;
        private const float Jolt = 1.2f, Pull = 1.5f;     // metres a second your hand has to go forward and back
        private const int BossDamage = 500, Force = 1200, Sees = ~0xC804;     // Sees: the layers the game's reticle stops at. Not 2 (zones nobody sees), 11, 14 (me) and 15

        internal static ConfigEntry<bool> On;
        internal static bool Owned => Progress.Get("own_spear") == 1;
        /// <summary>I have them on: no blades, a frame under each handle.</summary>
        internal static bool Out { get; private set; }
        private static bool wears;                        // Out, and not in a game where you hold something else

        private sealed class Spear
        {
            public GameObject Go, Line; public Vector3 Vel, At; public Quaternion Turn; public float Until, Since, Gone; public bool Stuck, Armed, Falls;
            public Transform To; public Collider In; public bool Held;        // in something that moves: At and Turn are then as that sees them
            public Vector3 Where => Go.transform.position;
        }
        private sealed class Rack { public GameObject Frame, Full; }

        private static readonly Spear[] mine = new Spear[2];
        private static readonly Rack[] racks = { new Rack(), new Rack() };
        private static readonly float[] next = new float[2], jolted = { -9f, -9f }, pressed = { -9f, -9f }, held = new float[2];
        private static readonly Vector3[] last = new Vector3[2], speed = new Vector3[2];
        private static readonly bool[] full = { true, true };
        private static float nextTell;
        private static GameObject reticle;                // the game had it off, and I switched it on
        private static readonly GameObject[] blades = new GameObject[4];
        private static readonly bool[] was = new bool[4];

        private static readonly Dictionary<int, Spear> flying = new Dictionary<int, Spear>();      // of the others: actor * 2 + hand
        private sealed class Other { public NetworkCosmetics Look; public readonly Rack[] Racks = { new Rack(), new Rack() }; }
        private static readonly Dictionary<int, Other> others = new Dictionary<int, Other>();
        private static readonly List<int> gone = new List<int>();
        private static float nextLook;

        private static bool looked;
        private static FieldInfo fSpear, fVel, fBlade, fFrom, fDir, fBooms;
        private static GameObject spear, blade;
        private static readonly FieldInfo fLeftBlade = Safe.Field(typeof(NetworkCosmetics), "leftBlade"), fRightBlade = Safe.Field(typeof(NetworkCosmetics), "rightBlade");

        internal static void Init()
        {
            On = Plugin.Cfg.Bind("Thunder spears", "Enabled", true, "Use the thunder spears once you own them.");
            Camera.onPreCull += LastMoment;
        }

        internal static void Patch(Harmony h)
        {
            var me = typeof(Spears);
            foreach (var t in new[] { typeof(global::Blades), typeof(NetworkBlades) }) Safe.Patch(h, Safe.Method(t, "Update"), prefix: Safe.Hook(me, nameof(NoBlades)));
            foreach (var t in new[] { typeof(WeaponSwap), typeof(NetworkWeaponSwap) }) Safe.Patch(h, Safe.Method(t, "Update"), prefix: Safe.Hook(me, nameof(NoSwap)));
        }
        private static bool NoBlades() => !wears;                      // B and Y would throw blades away, or draw new ones
        private static bool NoSwap() => !(Owned && On.Value && OVRInput.Get(Raw.RHandTrigger));      // stick and grip together are for the spears, not for the flare gun

        internal static void Buy()
        {
            if (Owned || !Progress.Spend(Cost)) return;
            Progress.Unlock("own_spear");
            Plugin.Say("The thunder spears are yours! Press a thumbstick in and hold the grip for 2 seconds");
        }

        internal static void Clear()
        {
            flying.Clear(); others.Clear(); spear = blade = null;
            for (int k = 0; k < 2; k++) { mine[k] = null; racks[k].Frame = racks[k].Full = null; next[k] = 0f; full[k] = true; }
            for (int i = 0; i < 4; i++) { blades[i] = null; was[i] = false; }
            wears = false; reticle = null;
        }
        /// <summary>Other graphics: they are built again.</summary>
        internal static void Rebuild() { foreach (var r in racks) Empty(r); foreach (var o in others.Values) foreach (var r in o.Racks) Empty(r); }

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
                Rope(mine[k], Drum(hand.position + hand.rotation * Wear.GripAt, hand.rotation * Wear.Grip));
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
        internal static void SlowTick() { if (PhotonNetwork.InRoom) Link.Publish("dgSpear", wears ? 1 : 0); }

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
                bool both = !dead && !menu && OVRInput.Get(k == 0 ? Raw.LThumbstick : Raw.RThumbstick) && OVRInput.Get(k == 0 ? Raw.LHandTrigger : Raw.RHandTrigger);
                if (!both) held[k] = 0f;
                else if (held[k] >= 0f && (held[k] += dt) > Hold) { held[k] = -1f; Change(k == 0); }
            }
            if (Out && (!Owned || !On.Value)) Out = false;
            if (Out && Link.Locked) { Link.SayLocked(); Out = false; }
            wears = Out && !StaticVariables.killed && (!Gym.Inside || Dungeon.Fight && Arms.Mine == Arms.Blades);
            Sheath(pm);
            Reticles(pm, wears && !dead && !menu && !(pm.menu != null && pm.menu.activeSelf));
            for (int k = 0; k < 2; k++)
            {
                var hand = k == 0 ? l : r;
                bool here = wears && (k == 0 || pm.rightSword == null || pm.rightSword.activeInHierarchy);      // the right one is away while the flare gun is out
                var turn = hand.rotation * Wear.Grip; var grip = hand.position + hand.rotation * Wear.GripAt;      // where the handle is, and where its blade would point
                bool ready = mine[k] == null && Time.time > next[k];
                if (ready && !full[k]) { full[k] = true; if (here) { Sfx.Me("reload", 0.25f, 0.8f); Arms.Buzz(k == 0, 0.25f, 0.05f); } }
                Rack_(racks[k], here, ready, grip, turn, hand);
                if (here && !dead && !menu)
                {
                    if (Mathf.Max(Vector3.Dot(speed[k], turn * Vector3.forward), Vector3.Dot(speed[k], hand.forward)) > Jolt) jolted[k] = Time.time;
                    if (OVRInput.GetDown(k == 0 ? Raw.Y : Raw.B)) pressed[k] = Time.time;
                    if (Time.time - jolted[k] < 0.3f && Time.time - pressed[k] < 0.3f) { pressed[k] = -9f; if (ready) Fire(k, grip, turn, hand); }
                }
                if (mine[k] != null) MySpear(k, grip, turn, dt);
            }
        }

        private static void Change(bool left)
        {
            if (!Out && !Owned) { if (Time.time > nextTell) { nextTell = Time.time + 20f; Plugin.Show("Buy the thunder spears in the shop first"); } return; }
            if (!Out && !On.Value) return;
            if (!Out && Link.Locked) { Link.SayLocked(); return; }
            Out = !Out;
            Sfx.Me("reload", 0.6f, Out ? 0.75f : 1f);
            Arms.Buzz(true, 0.8f, 0.15f); Arms.Buzz(false, 0.8f, 0.15f);
            SlowTick();
        }

        /// <summary>While I wear them my blades are gone, also the ones the game puts there again. Afterwards everything is as it was.</summary>
        private static void Sheath(PlayerManager pm)
        {
            for (int i = 0; i < 4; i++)
            {
                var b = i == 0 ? pm.leftBlade : i == 1 ? pm.leftBladeStub : i == 2 ? pm.rightBlade : pm.rightBladeStub;
                if (b != blades[i]) { blades[i] = b; was[i] = false; }
                if (b == null) continue;
                if (wears) { if (b.activeSelf) { was[i] = true; if (i % 2 == 0 && blades[i + 1] != null) was[i + 1] = false; b.SetActive(false); } }
                else if (was[i]) { was[i] = false; if (!(i < 2 ? StaticVariables.leftBladeEmpty : StaticVariables.rightBladeEmpty)) b.SetActive(true); }
            }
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
            if (g == null) { g = Beasts.Thing(model); if (g != null) g.name = "DoggoLeveling_" + model; }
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
            var s = mine[k] = new Spear { Vel = Aim(anchor, Seat(hand, turn)) * Speed, Until = Time.time + Flies };
            full[k] = false;
            Show(ref s.Go, "tspear", Seat(hand, turn), Quaternion.LookRotation(s.Vel));
            if (s.Go == null) { mine[k] = null; return; }
            Leaves(s.Where, s.Vel);
            Arms.Buzz(k == 0, 1f, 0.12f);
            Link.SendOwn("spear", s.Where, s.Vel, k);
        }

        private static void Leaves(Vector3 at, Vector3 vel)
        {
            Sfx.Play("launch", at, 0.7f, 14f, 1.3f);
            for (int i = 0; i < 5; i++) Air.Smoke(at, vel * (0.02f + 0.03f * i) + UnityEngine.Random.insideUnitSphere, 0.5f, 0.6f, new Color32(0xE4, 0xE0, 0xD8, 0xA0));
        }

        private static void Lose(int k)
        {
            var s = mine[k]; if (s == null) return;
            Empty(ref s.Go); Empty(ref s.Line); mine[k] = null; next[k] = Time.time + Reload;
        }

        private static void MySpear(int k, Vector3 hand, Quaternion turn, float dt)
        {
            var s = mine[k];
            if (s.Go == null || Link.Locked || StaticVariables.killed || s.Stuck && Time.time > s.Until) { Lose(k); Link.SendOwn("spearhit", Vector3.zero, 0f, k); return; }
            if (s.Stuck && Loose(s)) Fall(s);
            if (!s.Stuck)
            {
                if (Time.time > s.Until) { Explode(k); return; }                             // it has hit nothing in all that time
                if (!Fly(s, dt, out Vector3 at, out bool titan, out Transform to)) return;
                if (s.Falls) { s.Go.transform.position = at; Explode(k); return; }
                Stick(s, at, to, Lasts);
                Lands(at, titan);
                Arms.Buzz(k == 0, 0.6f, 0.08f);
                Link.SendOwn("spearstuck", s.Where, k, titan);
                return;
            }
            Follow(s);
            Vector3 there = (s.Where - hand).normalized;
            float back = Mathf.Max(-Vector3.Dot(speed[k], there), -Vector3.Dot(speed[k], turn * Vector3.forward));
            if (Time.time - s.Since > 0.2f && back < 0.6f) s.Armed = true;               // your arm coming back from the shot is not the pull
            if (s.Armed && back > Pull && !StaticVariables.grabbed) Explode(k);
        }

        private static void Explode(int k)
        {
            var at = mine[k].Where;
            Lose(k);
            Bang(at, Shown);
            Arms.Buzz(k == 0, 1f, 0.25f);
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
            s.Stuck = true; s.Since = Time.time; s.Until = Time.time + lasts;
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
        private static void Rope(Spear s, Vector3 hand)
        {
            var end = s.Where - s.Go.transform.forward * 0.7f; var way = end - hand; float far = way.magnitude;
            if (far < 0.2f) { Empty(ref s.Line); return; }
            Show(ref s.Line, "tcord", hand, Quaternion.LookRotation(way));
            if (s.Line != null) s.Line.transform.localScale = new Vector3(1f + far * 0.02f, 1f + far * 0.02f, far);       // far away it would be too thin to see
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
            int kills = 0;
            foreach (var t in Plugin.Alive())
            {
                var nape = Boomerang.Nape(t);
                var p = nape != null ? nape.position : t.transform.position + Vector3.up * t.transform.lossyScale.y;
                if (Vector3.Distance(p, at) < 1.3f + 0.17f * Mathf.Abs(p.y - t.transform.position.y) && Plugin.Cut(t, "spear")) kills++;
            }
            if (kills > 0) Progress.MostHits("best_spear", kills);
            foreach (var a in Lists.Of<NetworkArmouredTitanController>(1f))
            {
                var nape = Safe.Get<GameObject>(a, fArmNape);
                if (nape != null && Vector3.Distance(nape.transform.position, at) < 4f) a.NapeHit(BossDamage);
            }
            foreach (var w in Lists.Of<WarhammerController>(1f))          // she has no nape: anywhere on her
                if (Vector3.Distance(w.transform.position + Vector3.up * 6f, at) < 8f) w.DamageTaken(at, BossDamage, w.transform);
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
                    bool here = Handle(kv.Value, k, out var at, out var turn);
                    Rack_(kv.Value.Racks[k], here, !flying.ContainsKey(Key(kv.Key, k)), at, turn, here ? Holds(kv.Value, k) : null);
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
                    if (who == null || !(who.CustomProperties?["dgSpear"] is int on) || on != 1) continue;
                    gone.Remove(who.ActorNumber);
                    if (!others.TryGetValue(who.ActorNumber, out var o)) others[who.ActorNumber] = o = new Other();
                    if (o.Look != nc) o.Look = nc;
                    for (int k = 0; k < 2; k++) Bare(nc, k, false);
                }
            foreach (var a in gone)
            {
                var o = others[a];
                foreach (var r in o.Racks) Empty(r);
                if (o.Look != null) for (int k = 0; k < 2; k++) Bare(o.Look, k, true);
                others.Remove(a);
            }
        }
        private static void Bare(NetworkCosmetics nc, int k, bool shown)
        {
            var b = Safe.Get<GameObject>(nc, k == 0 ? fLeftBlade : fRightBlade);
            if (b != null) foreach (var r in b.GetComponentsInChildren<MeshRenderer>(true)) if (r.enabled != shown) r.enabled = shown;
        }
    }
}
