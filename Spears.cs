// Thunder spears: bought once with coins. While you have them, the box of the blades at each hip wears a holder (art/holder.bin, made by
// quest/tools/holder.py): three spears on the outer side of it. Press the grip with a hand at them: that hand takes one, and it hangs under its handle: a clamp on the handle, and in its swivel a cradle with the spear. Your blades stay. Press the grip of that hand twice: its spear flies to where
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
        private const float Speed = 90f, Shown = 11.5f, Reload = 2.5f, Twice = 0.35f /* two presses of the grip */, Reach = 0.28f /* a hand at the spears on the hip */, Flies = 20f, Lasts = 40f, Under = 0.135f, Deep = 0.42f /* from its middle to what it sticks in: the rest of it is inside */;
        private const float Pull = 1.5f;                  // metres a second your hand has to go back
        internal const int Most = 3, RangeCost = 2000, RangeLevels = 5;
        private const int BossDamage = 1000, Force = 1000, Sees = ~0xC804;     // Sees: the layers the game's reticle stops at. Not 2 (zones nobody sees), 11, 14 (me) and 15

        internal static ConfigEntry<bool> On;
        internal static bool Owned => Progress.Get("own_spear") == 1;
        /// <summary>I can use them: they are mine and on, or the game Fight for Shiganshina lends them to me.</summary>
        private static bool Use => Owned && On.Value || Shigan.Lends;
        private static bool RigUse() => Use;             // for the tests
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
        private sealed class Rack { public GameObject Clamp, Frame, Full; }

        private static readonly Spear[] mine = new Spear[2];
        private static readonly Rack[] racks = { new Rack(), new Rack() };
        private static readonly float[] next = new float[2], pressed = { -9f, -9f }, shift = { -1f, -1f };
        private static readonly int[] count = { Most, Most };
        private static readonly GameObject[] hips = new GameObject[2 * Most], holders = new GameObject[2];
        private static bool told;                         // the others know my numbers
        private static bool wasDead;
        private static readonly Vector3[] last = new Vector3[2], speed = new Vector3[2];
        private static readonly bool[] full = { true, true };
        private static float nextTell;
        private static GameObject reticle;                // the game had it off, and I switched it on

        private static readonly Dictionary<int, Spear> flying = new Dictionary<int, Spear>();      // of the others: actor * 2 + hand
        private sealed class Other { public NetworkCosmetics Look; public NetworkAssign Body; public int Count = Most + Most * 4; public bool Wears, Has; public readonly Rack[] Racks = { new Rack(), new Rack() }; public readonly GameObject[] Hips = new GameObject[2 * Most], Holders = new GameObject[2]; }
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
            for (int k = 0; k < 2; k++) { mine[k] = null; racks[k].Clamp = racks[k].Frame = racks[k].Full = null; next[k] = 0f; full[k] = true; on[k] = false; count[k] = Most; shift[k] = -1f; pressed[k] = -9f; }
            for (int i = 0; i < hips.Length; i++) hips[i] = null;
            holders[0] = holders[1] = null;
            wears = told = false; reticle = null;
        }
        /// <summary>Other graphics: they are built again.</summary>
        internal static void Rebuild() { foreach (var r in racks) Empty(r); for (int i = 0; i < hips.Length; i++) Empty(ref hips[i]); for (int k = 0; k < 2; k++) Empty(ref holders[k]); foreach (var o in others.Values) Gone(o); metal = null; }
        private static void Gone(Other o) { foreach (var r in o.Racks) Empty(r); for (int i = 0; i < o.Hips.Length; i++) Empty(ref o.Hips[i]); for (int k = 0; k < 2; k++) Empty(ref o.Holders[k]); }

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
        internal static void SlowTick()
        {
            if (!PhotonNetwork.InRoom) return;
            Link.Publish("dgSpear", wears ? 1 : 0);
            if (Use) { told = true; Link.Publish("dgSpearN", count[0] + count[1] * 4 + (on[0] ? 16 : 0) + (on[1] ? 32 : 0) + (mine[0] != null ? 64 : 0) + (mine[1] != null ? 128 : 0) + 256); }      // 256: the hands are told one by one
            else if (told) Link.Publish("dgSpearN", 0);      // switched off: no spears and no holder at my hips any more
        }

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
            bool can = Use && !StaticVariables.killed && (!Gym.Inside || Dungeon.Fight && Arms.Mine == Arms.Blades);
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
                var points = here && on[k] ? Quaternion.LookRotation(Aim(hand, Seat(grip, turn)), turn * Vector3.up) : Looks(turn);      // it points at where the reticle of this hand is: there it will fly
                Rack_(racks[k], here && (on[k] || mine[k] != null), on[k], grip, turn, points, hand);
                if (!(can && !dead && !menu) && OVRInput.GetDown(k == 0 ? Raw.LHandTrigger : Raw.RHandTrigger) && AtHip(hand.position) >= 0) WhyNot(dead, menu);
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

        /// <summary>A grip at the spears did nothing: say why, so that nobody has to guess.</summary>
        private static void WhyNot(bool dead, bool menu)
        {
            if (dead || Time.time < nextTell) return;
            string why = !Owned && !Shigan.Lends ? null                                      // no spears: nothing to say
                : !On.Value && !Shigan.Lends ? "Thunder spears are switched off. Shop, Weapons: Use it"
                : Gym.Inside ? "No thunder spears in here"
                : menu ? "Close the menu first, then take a thunder spear" : null;
            if (why == null) return;
            nextTell = Time.time + 4f;
            Plugin.Show(why);
        }

        // ---- at the hips, and the stations ----

        private static readonly Vector3[] hipAt = new Vector3[2], hipBase = new Vector3[2];
        private static readonly Quaternion[] hipTurn = { Quaternion.identity, Quaternion.identity };
        private static readonly Quaternion Lies = Quaternion.Euler(90f, 0f, 0f), BoxTurn = Quaternion.Euler(-110f, 0f, 0f);      // Lies: a spear in the holder points along the box, to the front. BoxTurn: how the game has its box on the body
        /// <summary>Where the holder of a side is: on the game's box of the blades itself, turned like it. Only without that box: under this head, where the game has its boxes.</summary>
        private static void HipPlace(GameObject box, Vector3 head, Vector3 looks, int k, out Vector3 at, out Quaternion turn, out Transform on)
        {
            if (box != null && box.activeInHierarchy) { on = box.transform; at = on.position; turn = on.rotation; return; }
            Vector3 flat = looks; flat.y = 0f;
            if (flat.sqrMagnitude < 0.01f) flat = Vector3.forward;
            var body = Quaternion.LookRotation(flat.normalized);
            on = null; at = head + body * new Vector3(k == 0 ? -0.24f : 0.3f, -0.8f, -0.3f); turn = body * BoxTurn;
        }
        /// <summary>Where a spear of a hip sits, as its box sees it: outside. The lowest goes last.</summary>
        private static Vector3 Slot(int k, int i) => k == 1 ? slots[i] : new Vector3(-slots[i].x, slots[i].y, slots[i].z);
        /// <summary>The holder of one hip and the spears that are left in it.</summary>
        private static void HipShow(GameObject[] holder, GameObject[] spears, int k, bool wears_, int shown, Vector3 at, Quaternion turn, Transform on)
        {
            var shape = wears_ ? Shape(k == 1 ? 0 : 1) : null;
            if (shape == null) Empty(ref holder[k]);
            else
            {
                if (holder[k] == null) holder[k] = Metal(shape, "tholder");
                if (holder[k] == null) shape = null;
                else { if (on != null && holder[k].transform.parent != on) holder[k].transform.SetParent(on, true); holder[k].transform.SetPositionAndRotation(at, turn); }
            }
            for (int i = 0; i < Most; i++)
            {
                if (shape == null || i >= shown) { Empty(ref spears[k * Most + i]); continue; }
                bool fresh = spears[k * Most + i] == null;
                Show(ref spears[k * Most + i], "tspear", at + turn * Slot(k, i), turn * Lies * Quaternion.Euler(0f, 0f, k == 1 ? 90f : -90f), on, fresh ? racked : 0f);
            }
        }
        private static void Hips(PlayerManager pm, Transform eye, bool can)
        {
            for (int k = 0; k < 2; k++)
            {
                HipPlace(k == 0 ? pm.leftHolder : pm.rightHolder, eye.position, eye.forward, k, out var at, out var turn, out var on);
                Shape(0);
                hipBase[k] = at; hipTurn[k] = turn; hipAt[k] = at + turn * Slot(k, 1);
                HipShow(holders, hips, k, can, can ? count[k] : 0, at, turn, on);
            }
        }
        /// <summary>At the holder of which hip a hand is: 0 the left one, -1 at none. All along its spears, and in to the middle of the box.</summary>
        private static int AtHip(Vector3 hand)
        {
            int best = -1; float near = Reach;
            for (int k = 0; k < 2; k++)
            {
                var q = Quaternion.Inverse(hipTurn[k]) * (hand - hipBase[k]);
                if (k == 0) q.x = -q.x;
                q.x -= Mathf.Clamp(q.x, 0f, slots[1].x); q.y -= Mathf.Clamp(q.y, slots[1].y - 0.52f * racked, slots[1].y + 0.464f * racked); q.z -= Mathf.Clamp(q.z, slots[0].z, slots[2].z);
                if (q.magnitude < near) { near = q.magnitude; best = k; }
            }
            return best;
        }

        // ---- the metal: art/holder.bin, clamp.bin and cradle.bin, made by quest/tools/holder.py ----

        private static readonly string[] files = { "holder.bin", "holder.bin", "clamp.bin", "cradle.bin" };      // the holder of the right hip, the same in a mirror for the left one, what is bolted to a handle, what grips the spear
        private static readonly Mesh[] shapes = new Mesh[4];
        private static readonly bool[] shapeRead = new bool[4];
        private static Material metal;
        private static Pet metalPet;                      // only its colours
        private static float racked = 0.8f;               // a spear in the holder is shown this much smaller
        private static readonly Vector3[] slots = { new Vector3(0.139f, 0.03f, -0.087f), new Vector3(0.139f, 0.03f, -0.014f), new Vector3(0.139f, 0.03f, 0.059f) };      // where the three spears sit, as the right box sees it. The file says it again
        /// <summary>One of the four shapes: the corners, where they look, and the number of the colour of each, as where it is on the strip of colours.</summary>
        private static Mesh Shape(int which)
        {
            if (shapeRead[which]) return shapes[which];
            shapeRead[which] = true;
            try
            {
                using (var st = typeof(Spears).Assembly.GetManifestResourceStream(files[which]))
                {
                    if (st == null) { Safe.Log.LogWarning("A part of the thunder spears is missing from the mod: " + files[which]); return null; }
                    using (var r = new System.IO.BinaryReader(st))
                    {
                        if (r.ReadInt32() != 0x31484744) return null;       // "DGH1"
                        float small = r.ReadSingle();
                        var at = new Vector3[Most];
                        for (int i = 0; i < Most; i++) at[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                        if (which < 2) { racked = small; at.CopyTo(slots, 0); }
                        int cn = r.ReadInt32(), vn = r.ReadInt32(), tn = r.ReadInt32();
                        var colours = new Pet { Id = "tholder", Name = "spear holder", Moves = "walk" };
                        for (int i = 0; i < cn; i++) colours.Parts.Add(new Pet.Part { Shape = 'b', Group = 'b', Size = Vector3.one, Colour = r.ReadInt32() });
                        metalPet = metalPet ?? colours;                     // the same four in every file
                        Vector3[] v = new Vector3[vn], n = new Vector3[vn];
                        var uv = new Vector2[vn];
                        var t = new int[tn];
                        for (int i = 0; i < vn; i++) v[i] = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) / 32767f;
                        for (int i = 0; i < vn; i++) n[i] = new Vector3(r.ReadSByte(), r.ReadSByte(), r.ReadSByte()) / 127f;
                        for (int i = 0; i < vn; i++) uv[i] = new Vector2((r.ReadByte() + 0.5f) / cn, 0.5f + 0.4f * (which < 2 ? n[i].z : n[i].y));      // lighter where it looks up
                        for (int i = 0; i < tn; i++) t[i] = r.ReadUInt16();
                        if (which == 1)
                        {
                            for (int i = 0; i < vn; i++) { v[i].x = -v[i].x; n[i].x = -n[i].x; }
                            for (int i = 0; i + 2 < tn; i += 3) { int x = t[i]; t[i] = t[i + 1]; t[i + 1] = x; }
                        }
                        shapes[which] = new Mesh { name = "DoggoLeveling_spears" + which, hideFlags = HideFlags.HideAndDontSave, vertices = v, normals = n, uv = uv, triangles = t };
                        shapes[which].RecalculateBounds();
                    }
                }
            }
            catch (Exception e) { Safe.WarnOnce("spears5", "spears: " + e); shapes[which] = null; }
            return shapes[which];
        }
        private static GameObject Metal(Mesh shape, string name)
        {
            if (shape == null || metalPet == null) return null;
            if (metal == null) metal = Pets.Paint(metalPet);
            if (metal == null) return null;
            var g = new GameObject("DoggoLeveling_" + name);
            g.AddComponent<MeshFilter>().sharedMesh = shape;
            var look = g.AddComponent<MeshRenderer>();
            look.sharedMaterial = metal;
            Detail.Dress(look);
            return g;
        }
        private static void Hang(ref GameObject g, int which, string name, Vector3 at, Quaternion turn, Transform on)
        {
            if (g == null) g = Metal(Shape(which), name);
            if (g == null) return;
            if (on != null && g.transform.parent != on) g.transform.SetParent(on, true);
            g.transform.SetPositionAndRotation(at, turn);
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
                if (!Use) return;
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
        private const int Fine = 13;
        private const float Usual = 0.0534f;             // of the game's own handle: when it cannot be measured
        private static float Shift(int k)
        {
            if (shift[k] >= 0f) return shift[k];
            var pm = PlayerManager.instance;
            var handle = pm == null ? null : k == 0 ? pm.leftSwordHandle : pm.rightSwordHandle;
            var hand = pm == null ? null : k == 0 ? pm.leftHandAnchor : pm.rightHandAnchor;
            if (handle == null || hand == null) return Usual;
            float low = 0f; bool any = false;
            var turn = hand.rotation * Wear.Grip; var grip = hand.position + hand.rotation * Wear.GripAt;
            foreach (var mf in handle.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null || mf.GetComponent<MeshRenderer>() == null || !mf.GetComponent<MeshRenderer>().enabled || mf.name.StartsWith("DoggoLeveling", StringComparison.Ordinal)) continue;
                var b = mf.sharedMesh.bounds;
                for (int i = 0; i < Fine * Fine * Fine; i++)      // all through its box, not only the corners: those are at its two ends, further from the grip than what counts
                {
                    var p = mf.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3(i % Fine, i / Fine % Fine, i / (Fine * Fine)) * (2f / (Fine - 1)) - Vector3.one));
                    var q = Quaternion.Inverse(turn) * (p - grip);
                    if (Mathf.Abs(q.z) < 0.12f && Mathf.Abs(q.x) < 0.08f) { low = any ? Mathf.Min(low, q.y) : q.y; any = true; }      // only what is around the grip, not the blade's end
                }
            }
            return shift[k] = any ? Mathf.Clamp(-low - 0.026f, 0f, 0.12f) : Usual;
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
        private static void Show(ref GameObject g, string model, Vector3 at, Quaternion turn, Transform on = null, float size = 0f)
        {
            if (g == null) { g = Bits.Thing(model); if (g != null) g.name = "DoggoLeveling_" + model; }
            if (g == null) return;
            if (size > 0f) g.transform.localScale = Vector3.one * size;
            if (on != null && g.transform.parent != on) g.transform.SetParent(on, true);
            g.transform.SetPositionAndRotation(at, turn);
        }
        private static void Empty(ref GameObject g) { if (g != null) Object.Destroy(g); g = null; }
        private static void Empty(Rack r) { Empty(ref r.Clamp); Empty(ref r.Frame); Empty(ref r.Full); }
        private static Vector3 Seat(Vector3 hand, Quaternion turn) => hand + turn * new Vector3(0f, -Under, 0f);      // its middle is right under the middle of the grip
        private static Quaternion Looks(Quaternion turn) => turn * Quaternion.Inverse(Wear.Grip);      // the blade looks up from the hand, the spear looks where the hand does
        private static Vector3 Drum(Vector3 hand, Quaternion turn) => Seat(hand, turn) + Looks(turn) * new Vector3(0f, 0.079f, -0.3f);      // the reel on the cradle (REEL in holder.py)
        /// <summary>points: where the spear looks. The cradle that grips it turns with it, in the swivel of the clamp on the handle.</summary>
        private static void Rack_(Rack r, bool here, bool loaded, Vector3 hand, Quaternion turn, Quaternion points, Transform on)
        {
            if (here) { Hang(ref r.Clamp, 2, "tclamp", hand, turn, on); Hang(ref r.Frame, 3, "track", Seat(hand, turn), points, on); } else { Empty(ref r.Clamp); Empty(ref r.Frame); }
            if (here && loaded) Show(ref r.Full, "tspear", Seat(hand, turn), points, on); else Empty(ref r.Full);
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
            if (!FairPlay.Whole && Time.time > nextTell) { nextTell = Time.time + 4f; Plugin.Show("Thunder spears are off: the leaderboard protection was changed. Start the game again"); }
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
            if (s.Go == null || StaticVariables.killed || s.Stuck && Time.time > s.Until) { Lose(k); Link.SendOwn("spearhit", Vector3.zero, 0f, k); return; }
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
        /// <summary>A hand wipes over this place: what is stuck there is gone, without an explosion. Everybody does it for the own ones, and the others are told. Returns how many of mine.</summary>
        internal static int Wiped(Vector3 at, float wide)
        {
            int n = 0;
            for (int k = 0; k < 2; k++)
            {
                var s = mine[k];
                if (s == null || s.Go == null || !s.Stuck || Vector3.Distance(s.Where, at) > wide) continue;
                Brushed(s.Where); Lose(k); n++;
                Bits.Buzz(k == 0, 0.8f, 0.2f);
                Link.SendOwn("spearhit", Vector3.zero, 0f, k);
            }
            foreach (var s in flying.Values) if (s.Go != null && s.Stuck && Vector3.Distance(s.Where, at) <= wide) Brushed(s.Where);      // gone when its owner says so
            return n;
        }
        private static void Brushed(Vector3 at) { Sfx.Play("tink", at, 1f, 40f, 0.5f); for (int i = 0; i < 4; i++) Air.Smoke(at, UnityEngine.Random.onUnitSphere * 3f, 1.2f, 0.7f, new Color32(0xDC, 0xD8, 0xD0, 0x80)); }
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

        private static readonly FieldInfo fArmNape = Safe.Field(typeof(NetworkArmouredTitanController), "nape"), fArmLegL = Safe.Field(typeof(NetworkArmouredTitanController), "leftLeg"), fArmLegR = Safe.Field(typeof(NetworkArmouredTitanController), "rightLeg"),
            fHer = Safe.Field(typeof(FemaleBodyStrikeMulti), "femaleControllerMulti"), fHerPart = Safe.Field(typeof(FemaleBodyStrikeMulti), "location");

        /// <summary>Only what has its nape close to it is hurt.</summary>
        private static void Blast(Vector3 at)
        {
            if (Dungeon.Fight) { Dungeon.Thrown(at, 3.5f, Force, Dungeon.Stunned); return; }
            Frost.Speared(at, Force);
            bool shigan = Shigan.Blast(at);                  // there the Armoured Titan has plates, and rules of his own
            Component one = null; float best = float.MaxValue;      // no blast that kills all around: only the one whose nape it is closest to, and it has to be right at it
            foreach (var t in Plugin.Alive())
            {
                var nape = Boomerang.Nape(t);
                var p = nape != null ? nape.position : t.transform.position + Vector3.up * t.transform.lossyScale.y;
                float d = Vector3.Distance(p, at);
                float tall = Mathf.Abs(p.y - t.transform.position.y);
                if (t is CrawlerAIMulti || t is CrawlerAI) tall = Mathf.Max(tall, 9f);      // he lies on his belly, but he is just as big
                if (d < 0.85f + 0.1f * tall && d < best) { best = d; one = t; }
            }
            if (one != null && Plugin.Cut(one, "spear")) { Progress.MostHits("best_spear", 1); Cuts.Number(Force); }
            foreach (var a in Lists.Of<NetworkArmouredTitanController>(1f))
            {
                if (shigan) break;
                var nape = Safe.Get<GameObject>(a, fArmNape);
                if (nape != null && Vector3.Distance(nape.transform.position, at) < 4f) { a.NapeHit(BossDamage); continue; }
                int leg = -1; float near = 4f;               // else the leg it went off at: the game shows the number itself
                for (int k = 0; k < 2; k++) { var l = Safe.Get<GameObject>(a, k == 0 ? fArmLegL : fArmLegR); if (l == null) continue; float d = Vector3.Distance(l.transform.position, at); if (d < near) { near = d; leg = k; } }
                if (leg >= 0) a.LegStrike(leg, BossDamage);
            }
            FemaleBodyStrikeMulti part = null; float nearest = 3.5f;      // the Female Titan: the part of her it went off at, like a cut there
            foreach (var f in Lists.Of<FemaleBodyStrikeMulti>(1f))
            {
                if (f == null) continue;
                var c = f.GetComponent<Collider>();
                float d = Vector3.Distance(f.transform.position, at); if (c != null && c.enabled) { var b = c.bounds; d = Mathf.Min(d, Vector3.Distance(Vector3.Min(Vector3.Max(at, b.min), b.max), at) + 1f); }
                if (d < nearest) { nearest = d; part = f; }
            }
            var her = part != null ? Safe.Get<FemaleControllerMulti>(part, fHer) : null;
            if (her != null && her.photonView != null)
            {
                int where = Safe.Get(part, fHerPart, 0);
                her.photonView.RPC("BloodSpray_RPC", RpcTarget.All, where);
                Cuts.Number(BossDamage);
                her.photonView.RPC("SwordStrike_RPC", RpcTarget.MasterClient, BossDamage, where);
            }
            foreach (var w in Lists.Of<WarhammerController>(1f))          // she has no nape: anywhere on her
                if (Vector3.Distance(w.transform.position + Vector3.up * 6f, at) < 6.8f) w.DamageTaken(at, BossDamage, w.transform);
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
        private static bool Handle(Other o, int k, out Vector3 at, out Quaternion turn) { bool ok = Wear.Hand(o.Look, k == 1, out at, out turn); at += turn * Wear.GripAt; turn *= Wear.Grip; at += turn * Vector3.down * (shift[k] >= 0f ? shift[k] : Usual); return ok; }      // his handle is taken to be like mine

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
                    if (here) Rack_(o.Racks[k], true, full_, at, turn, Looks(turn), Holds(o, k)); else Empty(o.Racks[k]);
                    int shown = Mathf.Min(Most, o.Count >> (k * 2) & 3) - (!each && here && full_ ? 1 : 0);
                    bool hip = o.Body != null && o.Has;
                    Transform box = null;
                    if (hip)
                    {
                        if (!Link.HeadPose(o.Body, out head, out _)) head = o.Body.transform.position;       // only for someone without the boxes: his head as the game shows it, not his name
                        HipPlace(k == 0 ? o.Body.leftHolder : o.Body.rightHolder, head, o.Body.transform.forward, k, out at, out turn, out box);
                    }
                    HipShow(o.Holders, o.Hips, k, hip, hip ? shown : 0, at, turn, box);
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
                    o.Has = counts && o.Count != 0;                                                    // 0: he has switched them off
                    if (o.Body == null) foreach (var na in Games.People()) if (na != null && na.photonView != null && na.photonView.OwnerActorNr == who.ActorNumber) o.Body = na;
                }
            foreach (var a in gone)
            {
                Gone(others[a]);
                others.Remove(a);
            }
        }
    }
}
