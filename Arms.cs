// The weapons for the dungeon, bought with coins: a long sword, a war hammer, a bow, four staffs with spells, a shield and armour.
// My own game says what I hit and tells the host; the others only see it fly. The same as arms.c of the Quest version.
using System.Collections.Generic;
using AoQShared;
using Photon.Pun;
using UnityEngine;
using Object = UnityEngine.Object;
using PunPlayer = Photon.Realtime.Player;
using Raw = OVRInput.RawButton;

namespace DoggoLeveling
{
    internal static class Arms
    {
        internal const int Blades = 0, Sword = 1, Hammer = 2, Bow = 3, Fire = 4, Ice = 5, Storm = 6, Healing = 7, ShieldPrice = 2500;
        private const int Knife = 8, Bomb = 9;           // thrown with the other hand
        // Things you carry and use up. Other hand: trigger = the next one, hold the grip to take it, let go to throw, or hold a potion to your mouth.
        internal const int Potion = 0, Bombs = 1, Knives = 2;
        internal struct Item { internal string Name, About, Key, Model; internal int Price, N, Most; }
        internal static readonly Item[] Items =
        {
            new Item { Name = "Potion", About = "Hold it to your mouth: 2 health.", Key = "dg_potion", Model = "potion", Price = 200, N = 1, Most = 10 },
            new Item { Name = "Bombs", About = "Hurt and stun everything within 3.5 metres.", Key = "dg_bomb", Model = "bomb", Price = 250, N = 2, Most = 10 },
            new Item { Name = "Throwing knives", About = "Fast and straight. Heads count double.", Key = "dg_knife", Model = "knife", Price = 150, N = 5, Most = 30 }
        };
        internal static int Count(int i) => Mathf.Clamp(Progress.Get(Items[i].Key), 0, Items[i].Most);
        internal static bool Room(int i) => Count(i) < Items[i].Most;
        internal static void Find(int i, int n) => Progress.Put(Items[i].Key, Mathf.Clamp(Count(i) + n, 0, Items[i].Most));
        internal static void BuyItem(int i)
        {
            if (!Room(i)) { Plugin.Say("You can't carry more of those", true); return; }
            if (!Pay(Items[i].Price)) return;
            Find(i, Items[i].N);
            Plugin.Say($"You have {Count(i)}: {Items[i].Name}");
        }

        // An upgrade for each weapon, bought once.
        internal struct Up { internal string Name, About; internal int Price; }
        internal static readonly Up[] Ups =
        {
            new Up { Name = "Poisoned blades", About = "What you cut is poisoned for 5 seconds.", Price = 2500 },
            new Up { Name = "Burning sword", About = "What you cut burns for 3 seconds.", Price = 3000 },
            new Up { Name = "Earthquake", About = "The hammer hits everything within 3.6 metres, not 1.8.", Price = 3500 },
            new Up { Name = "Triple arrows", About = "Three arrows at once.", Price = 4500 },
            new Up { Name = "Big fire", About = "The ball bursts half as wide again, and sets monsters on fire.", Price = 5000 },
            new Up { Name = "Deep freeze", About = "Ice stops small monsters completely.", Price = 4500 },
            new Up { Name = "Thunderstorm", About = "The lightning jumps to 6 more monsters, not 3.", Price = 6000 },
            new Up { Name = "Holy light", About = "Heals 2 health, every 8 seconds.", Price = 3500 }
        };
        internal static bool Better(int w) => Progress.Get("own_up" + w) == 1;
        internal static void BuyUp(int w)
        {
            if (Better(w)) return;
            if (!Owns(w)) { Plugin.Say("Buy the weapon first", true); return; }
            if (!Pay(Ups[w].Price)) return;
            Progress.Unlock("own_up" + w);
            Plugin.Say(All[w].Name + ": " + Ups[w].Name);
        }

        // What you are in the dungeon. Free, and you can change it any time.
        internal const int Knight = 1, Archer = 2, Mage = 3, Healer = 4;
        internal static readonly string[] Classes = { "No class", "Knight", "Archer", "Mage", "Healer" };
        internal static readonly string[] ClassAbout =
        {
            "Nothing special.", "1 more health, and blades, sword and hammer do 20% more damage.", "The bow does 30% more damage, throwing knives 50% more.",
            "Fire, ice and storm do 25% more damage, and shoot sooner.", "The healing staff gives 1 more health, and you heal 1 health every 25 seconds."
        };
        internal static int Class { get { int c = Progress.Get("dg_class"); return c > 0 && c < Classes.Length ? c : 0; } set { Progress.Put("dg_class", Mathf.Clamp(value, 0, Classes.Length - 1)); } }
        /// <summary>How much better my class is with this weapon.</summary>
        private static float Skill(int w)
        {
            int c = Class;
            return c == Knight && w <= Hammer ? 1.2f : c == Archer && w == Bow ? 1.3f : c == Archer && w == Knife ? 1.5f : c == Mage && w >= Fire && w <= Storm ? 1.25f : c == Healer && w == Healing ? 1.3f : 1f;
        }

        private static int strong;                       // how often I found strength in this dungeon
        internal static void Stronger() { if (strong < 6) strong++; }
        internal static void NewGame() { strong = 0; }
        internal static int Boost(int amount)
        {
            if (amount > 10000000) return amount;
            int fight = Extra.Skill(Extra.Fight), all = amount + amount * 25 * strong / 100 + amount * 10 * fight / 100;
            return fight >= 3 && UnityEngine.Random.value < (fight >= Extra.Nodes ? 0.2f : 0.1f) ? all * 3 : all;
        }
        private static int Heals => 1 + (Better(Healing) ? 1 : 0) + (Class == Healer ? 1 : 0);

        internal sealed class Arm { internal string Name, About, Model, Shot; internal int Price; internal float Wait; }

        internal static readonly Arm[] All =
        {
            new Arm { Name = "Blades", About = "What you always have: one in each hand. Fast." },
            new Arm { Name = "Long sword", About = "Twice as long as a blade. One swing cuts everything it goes through.", Price = 2000, Model = "w_sword" },
            new Arm { Name = "War hammer", About = "Slow and heavy. Stuns what it hits, and hurts what stands next to it.", Price = 3000, Model = "w_hammer" },
            new Arm { Name = "Bow", About = "In your other hand. Hold the trigger, pull your hand back, let go. Heads count double.", Price = 3500, Model = "w_bow", Shot = "arrow" },
            new Arm { Name = "Fire staff", About = "Trigger: a ball of fire that bursts and hurts everything around it.", Price = 4500, Model = "w_fire", Shot = "fireball", Wait = 1.3f },
            new Arm { Name = "Ice staff", About = "Trigger: fast shards of ice. What they hit is slow for 3 seconds.", Price = 4000, Model = "w_ice", Shot = "iceshard", Wait = 0.8f },
            new Arm { Name = "Storm staff", About = "Trigger: lightning that finds a monster in front of you and jumps to 3 more.", Price = 6000, Model = "w_storm", Wait = 1.7f },
            new Arm { Name = "Healing staff", About = "Trigger: a bolt of light. Grip: gives 1 health to everyone near you, every 12 seconds.", Price = 3000, Model = "w_heal", Shot = "lightball", Wait = 0.7f }
        };

        internal static bool Owns(int w) => w == 0 || Progress.Get("own_arm" + w) == 1;
        /// <summary>What is in my hand. 0 = the blades.</summary>
        internal static int Mine { get { int w = Progress.Get("dg_arm"); return w > 0 && w < All.Length && Owns(w) ? w : 0; } }
        internal static bool HasShield => Progress.Get("own_shield") == 1;
        internal static bool WantsShield => HasShield && Progress.Get("dg_shield") == 1;
        /// <summary>0 to 3: health on top of the first 3.</summary>
        internal static int Armour => Mathf.Clamp(Progress.Get("dg_armour"), 0, 3);
        internal static int ArmourPrice => Armour == 0 ? 1500 : Armour == 1 ? 3000 : 5000;
        /// <summary>The shield needs a free hand.</summary>
        private static bool ShieldOn(int w) => WantsShield && w != Blades && w != Bow;

        private static bool Pay(int price) { if (!Progress.Spend(price)) return false; Sfx.Me("buy", 0.6f); return true; }

        /// <summary>Buys it if needed, then takes it.</summary>
        internal static void Use(int w)
        {
            if (w < 0 || w >= All.Length) return;
            if (!Owns(w)) { if (!Pay(All[w].Price)) return; Progress.Unlock("own_arm" + w); }
            Progress.Put("dg_arm", w);
            Plugin.Say("In the dungeon you fight with: " + All[w].Name);
        }

        internal static void UseShield()
        {
            if (!HasShield) { if (!Pay(ShieldPrice)) return; Progress.Unlock("own_shield"); }
            Progress.Put("dg_shield", WantsShield ? 0 : 1);
            Plugin.Say(WantsShield ? "The shield is on your other arm, with the sword, the hammer and the staffs" : "The shield is off");
        }

        internal static void BuyArmour()
        {
            if (Armour >= 3 || !Pay(ArmourPrice)) return;
            Progress.Put("dg_armour", Armour + 1);
            Plugin.Say($"Armour {Armour} of 3: {Dungeon.MostHealth} health in the dungeon");
        }

        // ---- what is in the hands ----

        private sealed class Held { internal GameObject Weapon, Shield; internal int Kind = -1; internal NetworkCosmetics Look; }
        private sealed class Flying { internal GameObject Go; internal Vector3 At, Way; internal int Kind; internal bool Mine; internal float Ends, Power; }

        private static GameObject weapon, shield, nocked, bar, held;
        private static int heldItem = -1, pick;
        private static bool wasPull, wasHold;
        private static Vector3 offLast, offSpeed;
        private static float toldFull;
        private static int shotsSeen;
        private static int kind = -1;
        private static bool hadTrigger, hadGrip;
        private static float nextShot, nextHeal, nextHide, nextLook, buzzEnds;
        private static readonly Vector3[] lastTip = new Vector3[2];
        private static readonly bool[] hadTip = new bool[2];
        private static readonly float[] quick = new float[2];
        private static Vector3 lastHead;
        private static readonly Dictionary<int, float>[] cutAt = { new Dictionary<int, float>(), new Dictionary<int, float>() };       // each hand: when it can cut that monster again
        private static readonly List<Renderer> hidden = new List<Renderer>();
        private static readonly List<Flying> flying = new List<Flying>();
        private static readonly Dictionary<int, Held> theirs = new Dictionary<int, Held>();
        private static readonly System.Reflection.FieldInfo fLeft = Safe.Field(typeof(NetworkCosmetics), "leftHandle"), fRight = Safe.Field(typeof(NetworkCosmetics), "rightHandle");

        private static void Drop(ref GameObject g) { if (g != null) Object.Destroy(g); g = null; }

        private static void PutAway()
        {
            Drop(ref weapon); Drop(ref shield); Drop(ref nocked); Drop(ref bar); Drop(ref held);
            heldItem = -1;
            kind = -1;
            hadTip[0] = hadTip[1] = false;
            nextHide = 0f;
            foreach (var r in hidden) if (r != null) r.enabled = true;
            hidden.Clear();
            if (buzzEnds > 0f) { buzzEnds = 0f; OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.RTouch); OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.LTouch); }
        }

        /// <summary>The hands stop shaking, also when I am not in the dungeon.</summary>
        internal static void StopBuzz()
        {
            if (buzzEnds <= 0f || Time.time < buzzEnds) return;
            buzzEnds = 0f;
            OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.RTouch);
            OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.LTouch);
        }

        /// <summary>The dungeon is closed.</summary>
        internal static void Away()
        {
            if (kind >= 0 || weapon != null || bar != null) PutAway();
            if (flying.Count == 0 && theirs.Count == 0) return;
            foreach (var f in flying) if (f.Go != null) Object.Destroy(f.Go);
            foreach (var h in theirs.Values) { Drop(ref h.Weapon); Drop(ref h.Shield); }
            flying.Clear(); theirs.Clear();
        }

        internal static void Clear() { Away(); cutAt[0].Clear(); cutAt[1].Clear(); }

        /// <summary>A new level: the objects are gone.</summary>
        internal static void Forget() { weapon = shield = nocked = bar = held = null; heldItem = -1; kind = -1; hidden.Clear(); flying.Clear(); theirs.Clear(); }

        private static void Show(ref GameObject g, string model, Vector3 at, Quaternion turn)
        {
            if (g == null) g = Beasts.Thing(model);
            if (g != null) g.transform.SetPositionAndRotation(at, turn);
        }

        internal static void Buzz(bool left, float strong, float time)
        {
            OVRInput.SetControllerVibration(0.6f, strong, left ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch);
            buzzEnds = Time.time + time;
        }

        // ---- things that fly ----

        private static float SpeedOf(int w, float power) => w == Bow ? 16f + 34f * power : w == Fire ? 20f : w == Ice ? 30f : w == Knife ? 14f + 16f * power : w == Bomb ? 6f + 12f * power : 34f;
        private static string ShotOf(int w) => w == Knife ? "knife" : w == Bomb ? "bomb" : All[w].Shot;

        private static void Launch(int w, Vector3 at, Vector3 way, float power, bool mine)
        {
            if (flying.Count > 40 || ShotOf(w) == null) return;
            var f = new Flying { Go = Beasts.Thing(ShotOf(w)), At = at, Way = way.normalized * SpeedOf(w, power), Kind = w, Mine = mine, Ends = Time.time + 3f, Power = power };
            if (f.Go != null) f.Go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(way));
            flying.Add(f);
            Sfx.Play(w == Fire ? "launch" : w == Ice ? "spikes" : w == Bow || w >= Knife ? "throw" : "pop", at, 0.7f, 5f, w == Bow ? 1.6f : w == Ice ? 2f : 1.4f);
        }

        private static void Burst(Flying f)
        {
            if (f.Kind != Fire && f.Kind != Bomb)
            {
                for (int i = 0; i < 3; i++) Beasts.AddBit(f.Kind == Ice ? "iceshard" : "bspark", f.At, Random.insideUnitSphere * 4f, 0.4f, f.Kind == Ice ? 0.4f : 0.2f, 0.02f, true);
                return;
            }
            bool bomb = f.Kind == Bomb;
            float wide = bomb ? 3.5f : f.Mine && Better(Fire) ? 4.5f : 3f;
            Sfx.Play("blast", f.At, bomb ? 1f : 0.8f, bomb ? 14f : 8f, bomb ? 0.9f : 1.4f);
            Beasts.AddBit("burst", f.At, Vector3.up * 0.6f, 0.35f, 1f, wide * 1.6f, false);
            for (int i = 0; i < 8; i++) Beasts.AddBit(i % 2 == 1 ? "fireball" : "bspark", f.At, Random.insideUnitSphere * 8f, 0.5f, 1f, 0.1f, false);
            if (!f.Mine) return;
            foreach (var v in Dungeon.Views.ToArray())
            {
                if (!v.Stands) continue;
                float d = Vector3.Distance(Dungeon.Near(v, f.At), f.At) - v.Wide;
                if (d < wide) Dungeon.Cut(v, Mathf.RoundToInt((bomb ? 650f : 380f * Skill(Fire)) * (1f - 0.5f * Mathf.Clamp01(d / wide))), bomb ? Dungeon.Stunned : Better(Fire) ? Dungeon.Burning : 0);
            }
        }

        /// <summary>One step. False = it is gone.</summary>
        private static bool Fly(Flying f, float dt)
        {
            if (Time.time > f.Ends) return false;
            if (f.Kind == Bow) f.Way += Vector3.down * (7f * dt);
            if (f.Kind == Fire || f.Kind == Knife) f.Way += Vector3.down * (2f * dt);
            if (f.Kind == Bomb) f.Way += Vector3.down * (11f * dt);
            Vector3 to = f.At + f.Way * dt;
            if (f.Mine) Dungeon.PotsHit(f.At, to, 0.2f);
            bool wall = Paintball.Wall(f.At, to, out var hit);
            if (wall) to = hit.point;
            int steps = Mathf.Clamp(Mathf.CeilToInt((to - f.At).magnitude / 0.3f), 1, 12);
            for (int k = 1; k <= steps; k++)
            {
                var q = Vector3.Lerp(f.At, to, k / (float)steps);
                foreach (var v in Dungeon.Views)
                {
                    if (!v.Stands || Vector3.Distance(Dungeon.Near(v, q), q) > v.Wide + 0.2f) continue;
                    f.At = q;
                    if (f.Mine && f.Kind == Bow) Dungeon.Cut(v, Mathf.RoundToInt((130f + 420f * f.Power) * Skill(Bow) * (q.y - v.Feet.y > v.Tall * 0.72f ? 2f : 1f)), 0);
                    else if (f.Mine && f.Kind == Ice) Dungeon.Cut(v, Mathf.RoundToInt(190f * Skill(Ice)), Better(Ice) ? Dungeon.Slowed | Dungeon.Stunned : Dungeon.Slowed);
                    else if (f.Mine && f.Kind == Knife) Dungeon.Cut(v, Mathf.RoundToInt(240f * Skill(Knife) * (q.y - v.Feet.y > v.Tall * 0.72f ? 2f : 1f)), 0);
                    else if (f.Mine && f.Kind == Healing) Dungeon.Cut(v, Mathf.RoundToInt(170f * Skill(Healing)), 0);
                    Burst(f);
                    return false;
                }
            }
            f.At = to;
            if (wall) { Burst(f); return false; }
            if (f.Go != null) f.Go.transform.SetPositionAndRotation(f.At, f.Kind == Bomb ? Quaternion.LookRotation(f.Way) * Quaternion.Euler(Time.time * 500f % 360f, 0f, 0f) : f.Kind == Fire ? Quaternion.LookRotation(f.Way) * Quaternion.Euler(0f, 0f, Time.time * 300f % 360f) : Quaternion.LookRotation(f.Way));
            if (f.Kind == Fire && Random.value < 20f * dt) Beasts.AddBit("bspark", f.At, Random.insideUnitSphere, 0.4f, 0.25f, 0.02f, false);
            return true;
        }

        private static void Sparks(Vector3 a, Vector3 b)
        {
            int n = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(a, b) / 0.5f), 1, 26);
            for (int i = 0; i <= n; i++) Beasts.AddBit("bspark", Vector3.Lerp(a, b, i / (float)n) + Random.insideUnitSphere * 0.15f, Vector3.zero, 0.25f, 0.22f, 0.05f, false);
        }

        /// <summary>Lightning: to the monster closest to where I point, and on to three more.</summary>
        private static void Lightning(Vector3 at, Vector3 way)
        {
            Dungeon.View best = null;
            float least = 0.85f, damage = 330f * Skill(Storm);
            foreach (var v in Dungeon.Views)
            {
                var to = v.Feet + Vector3.up * (v.Tall * 0.6f) - at;
                if (!v.Stands || to.magnitude > 17f || Vector3.Dot(to.normalized, way) < least) continue;
                least = Vector3.Dot(to.normalized, way);
                best = v;
            }
            Sfx.Play("blast", at, 0.7f, 10f, 2.2f);
            if (best == null)
            {
                var end = Paintball.Wall(at, at + way * 12f, out var hit) ? hit.point : at + way * 12f;
                Sparks(at, end);
                Link.SendOwn("dunshot", Storm, at - Gym.Place, end - at, 1f);
                return;
            }
            var done = new HashSet<int>();
            var from = at;
            for (int k = 0; k < (Better(Storm) ? 7 : 4) && best != null; k++)
            {
                var mid = best.Feet + Vector3.up * (best.Tall * 0.6f);
                Sparks(from, mid);
                Link.SendOwn("dunshot", Storm, from - Gym.Place, mid - from, 1f);
                done.Add(best.Id);
                Dungeon.Cut(best, Mathf.RoundToInt(damage), 0);
                damage *= 0.65f;
                from = mid;
                best = null;
                float near = 6f;
                foreach (var v in Dungeon.Views)
                {
                    float d = Vector3.Distance(v.Feet + Vector3.up * (v.Tall * 0.6f), mid);
                    if (v.Stands && !done.Contains(v.Id) && d < near) { near = d; best = v; }
                }
            }
        }

        // ---- cutting ----

        /// <summary>Everything between a and b that is not further away than this. Each monster once in a while.</summary>
        private static void Swing(int h, Vector3 a, Vector3 b, float thick, int amount, int effect, float wait)
        {
            Dungeon.PotsHit(a, b, thick);
            foreach (var v in Dungeon.Views.ToArray())
            {
                if (!v.Stands || cutAt[h].TryGetValue(v.Id, out float until) && Time.time < until) continue;
                bool hit = false;
                for (int k = 0; k <= 6 && !hit; k++) { var q = Vector3.Lerp(a, b, k / 6f); hit = Vector3.Distance(q, Dungeon.Near(v, q)) <= v.Wide + thick; }
                if (!hit) continue;
                cutAt[h][v.Id] = Time.time + wait;
                Dungeon.Cut(v, amount, effect);
                Buzz(h == 0, 0.8f, 0.08f);
                if ((effect & Dungeon.Stunned) == 0) continue;
                foreach (var o in Dungeon.Views.ToArray())       // the hammer also hurts what stands next to it
                {
                    if (o == v || !o.Stands || Vector3.Distance(o.Feet, v.Feet) > (Better(Hammer) ? 3.6f : 1.8f) + o.Wide || cutAt[h].TryGetValue(o.Id, out float later) && Time.time < later) continue;
                    cutAt[h][o.Id] = Time.time + wait;
                    Dungeon.Cut(o, amount / 2, effect);
                }
            }
        }

        /// <summary>How fast this point of my weapon moves, without my own walking.</summary>
        private static float TipSpeed(int h, Vector3 tip, Vector3 head, float dt)
        {
            float v = hadTip[h] && dt > 0.001f ? (tip - lastTip[h] - (head - lastHead)).magnitude / dt : 0f;
            if (v > 60f) v = 0f;                         // I was put somewhere else
            quick[h] = Mathf.Lerp(quick[h], v, 0.5f);
            lastTip[h] = tip;
            hadTip[h] = true;
            return quick[h];
        }

        /// <summary>Does my shield stop something that comes from there?</summary>
        internal static bool Block(Vector3 from)
        {
            var pm = PlayerManager.instance;
            if (!ShieldOn(Mine) || pm == null || pm.centerEyeAnchor == null) return false;
            var hand = Paintball.LeftHanded.Value ? pm.rightHandAnchor : pm.leftHandAnchor;
            if (hand == null) return false;
            Vector3 way = from - pm.centerEyeAnchor.transform.position, front = hand.forward;
            way.y = front.y = 0f;
            if (way.magnitude < 0.5f || Vector3.Dot(way.normalized, front.normalized) < 0.45f) return false;
            Sfx.Me("tink", 1f);
            Buzz(!Paintball.LeftHanded.Value, 1f, 0.2f);
            Plugin.Show("Blocked!");
            for (int i = 0; i < 3; i++) Beasts.AddBit("bspark", hand.position, Random.insideUnitSphere * 3f, 0.4f, 0.15f, 0.02f, true);
            return true;
        }

        /// <summary>The things in my other hand.</summary>
        private static void Carry(Transform hand, bool lefty, bool menu, Vector3 head, float dt)
        {
            bool pull = !menu && OVRInput.Get(lefty ? Raw.RIndexTrigger : Raw.LIndexTrigger), hold = !menu && OVRInput.Get(lefty ? Raw.RHandTrigger : Raw.LHandTrigger);
            Vector3 at = hand.position, fast = (at - offLast) / Mathf.Max(dt, 0.002f);
            if (fast.magnitude < 40f) offSpeed = Vector3.Lerp(offSpeed, fast, 0.4f);
            offLast = at;
            bool have = Count(Potion) + Count(Bombs) + Count(Knives) > 0, fresh = pull && !wasPull && !hold, take = hold && !wasHold;
            wasPull = pull;
            wasHold = hold;
            if (have) for (int i = 0; i < Items.Length && Count(pick) == 0; i++) pick = (pick + 1) % Items.Length;
            if (fresh)
            {
                if (!have) Plugin.Show("You carry nothing. Buy potions, bombs and knives in the shop");
                else
                {
                    do pick = (pick + 1) % Items.Length; while (Count(pick) == 0);
                    Plugin.Show($"{Items[pick].Name}: {Count(pick)}. Hold this grip to take one");
                }
            }
            if (take && have && heldItem < 0) { heldItem = pick; Sfx.Me("tink", 0.3f); }
            if (heldItem < 0) return;
            if (hold)
            {
                Show(ref held, Items[heldItem].Model, at, hand.rotation);
                if (heldItem != Potion || Vector3.Distance(at, head) > 0.27f) return;
                if (Dungeon.Health >= Dungeon.MostHealth)
                {
                    if (Time.time > toldFull) { toldFull = Time.time + 3f; Plugin.Show("You are healthy already"); }
                    return;
                }
                Find(Potion, -1);
                Dungeon.Heal(Extra.Skill(Extra.Life) >= 2 ? 3 : 2);
                Sfx.Me("splat", 0.6f);
            }
            else if (heldItem != Potion && offSpeed.magnitude > 1.6f)
            {
                bool knife = heldItem == Knives;
                float power = Mathf.Clamp01(knife ? offSpeed.magnitude / 6f : offSpeed.magnitude * 1.7f / 16f);
                Find(heldItem, -1);
                Launch(knife ? Knife : Bomb, at, offSpeed, power, true);
                Link.SendOwn("dunshot", knife ? Knife : Bomb, at - Gym.Place, offSpeed.normalized, power);
                Buzz(!lefty, 0.5f, 0.06f);
            }
            Drop(ref held);
            heldItem = -1;
        }

        private static void Fighting(PlayerManager pm, float dt)
        {
            bool lefty = Paintball.LeftHanded.Value;
            Transform main = lefty ? pm.leftHandAnchor : pm.rightHandAnchor, off = lefty ? pm.rightHandAnchor : pm.leftHandAnchor;
            if (main == null || off == null || pm.centerEyeAnchor == null || StaticVariables.killed) { PutAway(); return; }
            int w = Mine, h = lefty ? 0 : 1;
            float now = Time.time;
            bool menu = AoQMM.ModMenu.IsOpen;
            bool pull = !menu && OVRInput.Get(lefty ? Raw.LIndexTrigger : Raw.RIndexTrigger), fresh = pull && !hadTrigger, letGo = !pull && hadTrigger && !menu;
            bool grip = !menu && OVRInput.Get(lefty ? Raw.LHandTrigger : Raw.RHandTrigger), grab = grip && !hadGrip;
            hadTrigger = pull;
            hadGrip = grip;
            Vector3 head = pm.centerEyeAnchor.transform.position, ahead = main.forward;
            if (buzzEnds > 0f && now > buzzEnds) { buzzEnds = 0f; OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.RTouch); OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.LTouch); }
            if (kind != w) { PutAway(); kind = w; }
            if (w != Blades)
            {
                Show(ref weapon, All[w].Model, w == Bow ? off.position : main.position, w == Bow ? off.rotation : main.rotation);
                if (now > nextHide)                      // the game's own blades would stick out of it
                {
                    nextHide = now + 0.3f;
                    foreach (var hand in new[] { main, off })
                        foreach (var r in hand.GetComponentsInChildren<Renderer>())
                            if (r.enabled && (r is MeshRenderer || r is SkinnedMeshRenderer)) { r.enabled = false; hidden.Add(r); }
                }
            }
            if (ShieldOn(w)) Show(ref shield, "w_shield", off.position, off.rotation); else Drop(ref shield);
            Carry(off, lefty, menu, head, dt);
            // my health, over the other hand
            Show(ref bar, "fillred", off.TransformPoint(new Vector3(-0.06f, 0f, 0f)) + Vector3.up * 0.13f, off.rotation);
            if (bar != null) bar.transform.localScale = new Vector3(0.012f * Mathf.Clamp01(Dungeon.Health / (float)Dungeon.MostHealth) + 0.0001f, 0.03f, 0.1f);

            if (w == Blades)
                for (int k = 0; k < 2; k++)
                {
                    var blade = k == 0 ? pm.leftBlade : pm.rightBlade;
                    var hand = k == 0 ? pm.leftHandAnchor : pm.rightHandAnchor;
                    var r = blade != null && blade.activeInHierarchy ? blade.GetComponentInChildren<Renderer>() : null;
                    if (r == null) { hadTip[k] = false; continue; }
                    Vector3 mid = r.bounds.center, tip = mid + (mid - hand.position);
                    if ((tip - hand.position).magnitude > 2.5f) tip = mid;
                    float force = k == 0 ? StaticVariables.leftForce : StaticVariables.rightForce, v = TipSpeed(k, tip, head, dt);
                    float hit = Mathf.Max(force >= 150f ? force : 0f, v > 3.5f ? Mathf.Min(v * 45f, 900f) : 0f);
                    if (hit > 0f) Swing(k, Vector3.Lerp(hand.position, tip, 0.2f), tip, 0.3f, Mathf.RoundToInt(Mathf.Min(hit, 1000000f) * Skill(Blades)), Better(Blades) ? Dungeon.Poisoned : 0, 0.32f);
                }
            else if (w == Sword || w == Hammer)
            {
                bool sword = w == Sword;
                float len = sword ? 1.5f : 1.05f, v = TipSpeed(h, main.position + ahead * len, head, dt), force = h == 0 ? StaticVariables.leftForce : StaticVariables.rightForce;
                float hit = Mathf.Max(force >= 5000f ? force : 0f, v > 3.5f ? Mathf.Min(v * (sword ? 48f : 80f), sword ? 1100f : 1700f) : 0f);
                if (hit > 0f) Swing(h, main.position + ahead * (sword ? 0.25f : 0.8f), main.position + ahead * len, sword ? 0.22f : 0.32f, Mathf.RoundToInt(Mathf.Min(hit, 1000000f) * Skill(w)), sword ? Better(Sword) ? Dungeon.Burning : 0 : Dungeon.Stunned, sword ? 0.4f : 0.8f);
            }
            else if (w == Bow)
            {
                float draw = Mathf.Clamp01((Vector3.Distance(main.position, off.position) - 0.15f) / 0.5f);
                Vector3 way = off.position - main.position;
                way = way.magnitude > 0.12f ? way.normalized : off.forward;
                if (pull && now > nextShot)
                {
                    Show(ref nocked, "arrow", main.position + way * 0.35f, Quaternion.LookRotation(way));
                    if (weapon != null) weapon.transform.rotation = Quaternion.LookRotation(way, off.up);
                }
                else Drop(ref nocked);
                if (letGo && now > nextShot && draw > 0.12f)
                {
                    nextShot = now + 0.45f;
                    int more = Better(Bow) ? 1 : 0;
                    for (int k = -more; k <= more; k++)
                    {
                        var one = Quaternion.Euler(0f, k * 7f, 0f) * way;
                        Launch(Bow, off.position, one, draw, true);
                        Link.SendOwn("dunshot", Bow, off.position - Gym.Place, one, draw);
                    }
                    Buzz(!lefty, 0.7f, 0.08f);
                }
            }
            else
            {
                Vector3 tip = main.position + ahead * 0.95f;
                if (fresh && now > nextShot && !Paintball.Wall(main.position, tip, out _))
                {
                    nextShot = now + All[w].Wait * (Class == Mage ? 0.8f : 1f);
                    Buzz(lefty, 0.8f, 0.1f);
                    if (w == Storm) Lightning(tip, ahead);
                    else { Launch(w, tip, ahead, 1f, true); Link.SendOwn("dunshot", w, tip - Gym.Place, ahead, 1f); }
                }
                if (w == Healing && grab)
                {
                    if (now < nextHeal) Plugin.Show($"The healing staff needs {Mathf.CeilToInt(nextHeal - now)} more seconds");
                    else
                    {
                        nextHeal = now + (Better(Healing) ? 8f : 12f);
                        Link.SendOwn("dunheal", head - Gym.Place, Heals);
                        Beasts.AddRing(head + Vector3.down * 1.5f);
                        Dungeon.Heal(Heals);
                        Sfx.Me("flagwin", 0.4f);
                    }
                }
            }
            lastHead = head;
        }

        // ---- every frame ----

        internal static void Tick(float dt)
        {
            var pm = PlayerManager.instance;
            if (Gym.Inside && pm != null) Fighting(pm, dt); else if (kind >= 0) PutAway();
            for (int i = flying.Count - 1; i >= 0; i--)
                if (!Fly(flying[i], dt)) { if (flying[i].Go != null) Object.Destroy(flying[i].Go); flying.RemoveAt(i); }
            if (Time.time > nextLook) { nextLook = Time.time + 0.5f; Look(); }
            foreach (var kv in theirs)                   // what the others hold
            {
                int w = kv.Value.Kind % 10;
                if (kv.Value.Look == null) continue;
                bool lefty = PhotonNetwork.InRoom && PhotonNetwork.CurrentRoom.GetPlayer(kv.Key)?.CustomProperties?["dgLeft"] is bool l && l;
                MeshRenderer main = Safe.Get<MeshRenderer>(kv.Value.Look, lefty ? fLeft : fRight), off = Safe.Get<MeshRenderer>(kv.Value.Look, lefty ? fRight : fLeft), on = w == Bow ? off : main;
                if (w > 0 && w < All.Length && on != null) Show(ref kv.Value.Weapon, All[w].Model, on.transform.position, Quaternion.LookRotation(-on.transform.forward, on.transform.up));       // the blade points along -z
                if (kv.Value.Kind >= 10 && off != null) Show(ref kv.Value.Shield, "w_shield", off.transform.position, Quaternion.LookRotation(-off.transform.forward, off.transform.up));
            }
        }

        private static int ArmOf(PunPlayer who) => who != null && who.CustomProperties != null && who.CustomProperties.ContainsKey("dgArm") && who.CustomProperties["dgArm"] is int w && w > 0 && w < 18 ? w : 0;

        private static void Look()
        {
            if (!PhotonNetwork.InRoom) return;
            var here = new HashSet<int>();
            foreach (var nc in Object.FindObjectsOfType<NetworkCosmetics>())
            {
                if (nc.photonView == null || nc.photonView.IsMine || !Gym.Contains(nc.transform.position)) continue;
                int actor = nc.photonView.OwnerActorNr, w = ArmOf(PhotonNetwork.CurrentRoom.GetPlayer(actor));
                here.Add(actor);
                if (!theirs.TryGetValue(actor, out var h)) theirs[actor] = h = new Held();
                h.Look = nc;
                if (h.Kind != w) { Drop(ref h.Weapon); Drop(ref h.Shield); h.Kind = w; }
            }
            foreach (int a in new List<int>(theirs.Keys)) if (!here.Contains(a)) { Drop(ref theirs[a].Weapon); Drop(ref theirs[a].Shield); theirs.Remove(a); }
        }

        /// <summary>Other graphics: they are built again.</summary>
        internal static void Rebuild() { Drop(ref weapon); Drop(ref shield); Drop(ref nocked); Drop(ref bar); foreach (var h in theirs.Values) { Drop(ref h.Weapon); Drop(ref h.Shield); } }

        internal static void SlowTick() { if (PhotonNetwork.InRoom) Link.Publish("dgArm", Mine + (ShieldOn(Mine) ? 10 : 0)); }

        internal static void Message(PunPlayer from, string what, object[] d)
        {
            if (!Dungeon.Here) return;
            if (what == "dunshot")
            {
                if (d.Length < 5 || !(d[1] is int w) || !(d[2] is Vector3 at) || !(d[3] is Vector3 way) || !(d[4] is float power) || w < Bow || w > Bomb) return;
                if (!(at.sqrMagnitude < 3600f) || !(way.sqrMagnitude < 1600f) || !(way.sqrMagnitude > 0.003f) || !(power >= 0f) || !Link.Ready(from, "dunshot" + shotsSeen++ % 8, 0.02f)) return;
                at += Gym.Place;
                if (w == Storm) { Sparks(at, at + way); Sfx.Play("blast", at, 0.6f, 8f, 2.2f); } else Launch(w, at, way, Mathf.Clamp01(power), false);
                return;
            }
            var pm = PlayerManager.instance;
            if (d.Length < 2 || !(d[1] is Vector3 middle) || !(middle.sqrMagnitude < 3600f) || !Link.Ready(from, "dunheal", 7f)) return;
            middle += Gym.Place;
            Beasts.AddRing(middle + Vector3.down * 1.5f);
            if (pm != null && pm.centerEyeAnchor != null && Vector3.Distance(pm.centerEyeAnchor.transform.position, middle) < 7f) Dungeon.Heal(d.Length > 2 && d[2] is int much ? Mathf.Clamp(much, 1, 3) : 1);
        }
    }
}
