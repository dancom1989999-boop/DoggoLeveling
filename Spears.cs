// Thunder spears: bought once with coins. Press a thumbstick in and hold the grip for two seconds: the blades come off, and under
// each handle hangs a frame with a spear. Jolt your arm forward and press B (right) or Y (left): it flies and sticks where it hits, with a
// cord to your hand. It explodes when you pull that hand back, and only what is close to a nape is hurt.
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
        private const float Speed = 90f, Drop = 5f, Shown = 8f, Reload = 2.5f, Hold = 2f, Lasts = 40f, Cord = 140f, Under = 0.135f;
        private const float Jolt = 1.2f, Pull = 1.5f;     // metres a second your hand has to go forward and back
        private const int BossDamage = 500, Force = 1200;

        internal static ConfigEntry<bool> On;
        internal static bool Owned => Progress.Get("own_spear") == 1;
        /// <summary>I have them on: no blades, a frame under each handle.</summary>
        internal static bool Out { get; private set; }
        private static bool wears;                        // Out, and not in a game where you hold something else

        private sealed class Spear
        {
            public GameObject Go, Line; public Vector3 Vel, At; public Quaternion Turn; public float Until, Since, Gone; public bool Stuck, Armed;
            public Transform To; public bool Held;        // in something that moves: At and Turn are then as that sees them
            public Vector3 Where => Go.transform.position;
        }
        private sealed class Rack { public GameObject Frame, Full; }

        private static readonly Spear[] mine = new Spear[2];
        private static readonly Rack[] racks = { new Rack(), new Rack() };
        private static readonly float[] next = new float[2], jolted = { -9f, -9f }, pressed = { -9f, -9f }, held = new float[2];
        private static readonly Vector3[] last = new Vector3[2], speed = new Vector3[2];
        private static readonly bool[] full = { true, true };
        private static float nextTell;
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
            wears = false;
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
            for (int k = 0; k < 2; k++)
            {
                var hand = k == 0 ? l : r;
                bool here = wears && (k == 0 || pm.rightSword == null || pm.rightSword.activeInHierarchy);      // the right one is away while the flare gun is out
                var turn = hand.rotation * Wear.Grip; var grip = hand.position + hand.rotation * Wear.GripAt;      // where the handle is, and where its blade would point
                bool ready = mine[k] == null && Time.time > next[k];
                if (ready && !full[k]) { full[k] = true; if (here) { Sfx.Me("reload", 0.25f, 0.8f); Arms.Buzz(k == 0, 0.25f, 0.05f); } }
                Rack_(racks[k], here, ready, grip, turn);
                if (here && !dead && !menu)
                {
                    if (Vector3.Dot(speed[k], turn * Vector3.forward) > Jolt) jolted[k] = Time.time;
                    if (OVRInput.GetDown(k == 0 ? Raw.Y : Raw.B)) pressed[k] = Time.time;
                    if (Time.time - jolted[k] < 0.3f && Time.time - pressed[k] < 0.3f) { pressed[k] = -9f; if (ready) Fire(k, grip, turn); }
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

        private static void Show(ref GameObject g, string model, Vector3 at, Quaternion turn)
        {
            if (g == null) { g = Beasts.Thing(model); if (g != null) g.name = "DoggoLeveling_" + model; }
            if (g != null) g.transform.SetPositionAndRotation(at, turn);
        }
        private static void Empty(ref GameObject g) { if (g != null) Object.Destroy(g); g = null; }
        private static void Empty(Rack r) { Empty(ref r.Frame); Empty(ref r.Full); }
        private static Vector3 Seat(Vector3 hand, Quaternion turn) => hand + turn * new Vector3(0f, -Under, 0.16f);
        private static Vector3 Drum(Vector3 hand, Quaternion turn) => hand + turn * new Vector3(0f, -0.105f, -0.19f);
        private static void Rack_(Rack r, bool here, bool loaded, Vector3 hand, Quaternion turn)
        {
            if (here) Show(ref r.Frame, "track", hand, turn); else Empty(ref r.Frame);
            if (here && loaded) Show(ref r.Full, "tspear", Seat(hand, turn), turn); else Empty(ref r.Full);
        }

        private static void Fire(int k, Vector3 hand, Quaternion turn)
        {
            FairPlay.Shot("a thunder spear");
            if (FairPlay.Counts || !FairPlay.Whole) return;              // it only flies when its kills don't count
            var s = mine[k] = new Spear { Vel = turn * Vector3.forward * Speed, Until = Time.time + 5f };
            full[k] = false;
            Show(ref s.Go, "tspear", Seat(hand, turn), turn);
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
            if (s.Go == null || Time.time > s.Until || Link.Locked || StaticVariables.killed || s.Held && s.To == null) { Lose(k); Link.SendOwn("spearhit", Vector3.zero, 0f, k); return; }
            if (!s.Stuck)
            {
                Vector3 from = s.Where;
                s.Vel += Vector3.down * Drop * dt;
                s.Gone += s.Vel.magnitude * dt;
                var way = s.Vel * dt;
                bool monster = Dungeon.Touches(from, from + way, out Vector3 there), hit = Hits(from, way, out Vector3 at, out bool titan, out Transform to) || monster;
                if (monster) { at = there; to = null; }
                if (!hit) { s.Go.transform.SetPositionAndRotation(from + way, Quaternion.LookRotation(s.Vel)); Trail(s, dt); }
                else
                {
                    Stick(s, at, titan ? to : null, Lasts);
                    Lands(at, titan || monster);
                    Arms.Buzz(k == 0, 0.6f, 0.08f);
                    Link.SendOwn("spearstuck", s.Where, k, titan);
                }
            }
            else
            {
                Follow(s);
                Vector3 to = (s.Where - hand).normalized;
                float back = Mathf.Max(-Vector3.Dot(speed[k], to), -Vector3.Dot(speed[k], turn * Vector3.forward));
                if (Time.time - s.Since > 0.2f && back < 0.6f) s.Armed = true;               // your arm coming back from the shot is not the pull
                if (s.Armed && back > Pull && !StaticVariables.grabbed)
                {
                    var at = s.Where;
                    Lose(k);
                    Bang(at, Shown);
                    Arms.Buzz(k == 0, 1f, 0.25f);
                    Link.SendOwn("spearhit", at, Shown, k);
                    Blast(at);
                    return;
                }
            }
            if (Vector3.Distance(s.Where, hand) > Cord) { Lose(k); Link.SendOwn("spearhit", Vector3.zero, 0f, k); return; }
            Rope(s, Drum(hand, turn));
        }

        /// <summary>The point is in it, and it goes along when that moves.</summary>
        private static void Stick(Spear s, Vector3 at, Transform to, float lasts)
        {
            var turn = s.Vel.sqrMagnitude > 0.01f ? Quaternion.LookRotation(s.Vel) : s.Go.transform.rotation;
            s.Stuck = true; s.Since = Time.time; s.Until = Time.time + lasts;
            s.Go.transform.SetPositionAndRotation(at - turn * Vector3.forward * 0.42f, turn);
            s.To = to; s.Held = to != null;
            if (!s.Held) return;
            s.At = to.InverseTransformPoint(s.Where); s.Turn = Quaternion.Inverse(to.rotation) * turn;
        }
        private static void Follow(Spear s) { if (s.To != null) s.Go.transform.SetPositionAndRotation(s.To.TransformPoint(s.At), s.To.rotation * s.Turn); }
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

        /// <summary>Does it hit something on this bit of the way, and is that a titan? Not me, and not the wide zones titans see you with.</summary>
        private static bool Hits(Vector3 from, Vector3 way, out Vector3 at, out bool titan, out Transform to)
        {
            at = from;
            titan = false; to = null;
            var pm = PlayerManager.instance;
            var me = pm != null && pm.player != null ? pm.player.transform.root : null;
            float first = float.MaxValue;
            foreach (var h in Physics.RaycastAll(from, way.normalized, way.magnitude, ~0, QueryTriggerInteraction.Collide))
            {
                var c = h.collider;
                bool isTitan = false;
                if (h.distance >= first || Titans.Ghostly(c) || (me != null && c.transform.IsChildOf(me))) continue;
                if (c.isTrigger)                         // a titan's hit zones are triggers
                {
                    if (c is SphereCollider s && s.radius * c.transform.lossyScale.x > 6f) continue;
                    if (!IsTitan(c)) continue;
                    isTitan = true;
                }
                first = h.distance;
                titan = isTitan || IsTitan(c);
                to = c.transform;
                at = h.distance > 0f ? h.point : from;   // distance 0 = it started inside
            }
            return first < float.MaxValue;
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
            var s = new Spear { Vel = Vector3.ClampMagnitude(vel, 150f), Until = Time.time + 5f };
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
            if (titan) foreach (var c in Physics.OverlapSphere(at, 0.9f, ~0, QueryTriggerInteraction.Collide)) if (!(c is SphereCollider b && b.radius * c.transform.lossyScale.x > 6f) && IsTitan(c)) { to = c.transform; break; }
            Stick(s, at + (known ? s.Vel.normalized * 0.42f : Vector3.zero), to, known ? Lasts + 2f : 2f);       // an older version: it goes away by itself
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

        private static bool Handle(Other o, int k, out Vector3 at, out Quaternion turn) { bool ok = Wear.Hand(o.Look, k == 1, out at, out turn); at += turn * Wear.GripAt; turn *= Wear.Grip; return ok; }

        // The owner's machine says where it ends.
        private static void Theirs(float dt)
        {
            if (Time.time > nextLook) { nextLook = Time.time + 0.5f; Look(); }
            foreach (var kv in others)
                for (int k = 0; k < 2; k++)
                {
                    bool here = Handle(kv.Value, k, out var at, out var turn);
                    Rack_(kv.Value.Racks[k], here, !flying.ContainsKey(Key(kv.Key, k)), at, turn);
                }
            if (flying.Count == 0) return;
            gone.Clear();
            foreach (var kv in flying)
            {
                var s = kv.Value;
                if (s.Go == null || Time.time > s.Until) { gone.Add(kv.Key); continue; }
                if (s.Stuck) Follow(s);
                else
                {
                    s.Vel += Vector3.down * Drop * dt;
                    s.Gone += s.Vel.magnitude * dt;
                    s.Go.transform.SetPositionAndRotation(s.Where + s.Vel * dt, Quaternion.LookRotation(s.Vel));
                    Trail(s, dt);
                }
                if (others.TryGetValue(kv.Key / 2, out var o) && Handle(o, kv.Key % 2, out var at, out var turn)) Rope(s, Drum(at, turn)); else Empty(ref s.Line);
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
