// What stands in a room of the dungeon besides monsters: the look of the jungle, the ice and the lava, traps, treasure chests, and the
// merchant who comes after each boss. The same as rooms.c of the Quest version.
// Traps and chests are worked out by each player's own game: which traps stand where follows from the number of the room, so nobody has to
// send them. A trap looks at my own feet, and every player finds their own things in a chest.
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
using Raw = OVRInput.RawButton;

namespace DoggoLeveling
{
    internal static class Rooms
    {
        /// <summary>The room number of the shop is this + the room before it.</summary>
        internal const int Shop = 1000;
        /// <summary>The dragon.</summary>
        internal const int Last = 30;
        private const int Jungle = 1, Ice = 2, Lava = 3;
        private static readonly string[] Names = { "the old dungeon", "the jungle", "the ice caves", "the lava halls", "the shop" };
        private static readonly Color[] Tints = { Color.white, new Color(0.37f, 0.455f, 0.267f, 0.3f), new Color(0.66f, 0.816f, 0.918f, 0.4f), new Color(0.384f, 0.22f, 0.18f, 0.3f), new Color(0.478f, 0.361f, 0.275f, 0.3f) };       // a = how bright the stone was

        internal static int Theme(int room) => room >= Shop ? 4 : room >= Last ? Lava : (room < 1 ? 0 : (room - 1) / 5) % 4;
        internal static string Name(int room) => Names[Theme(room)];
        /// <summary>Easy pays less, nightmare more.</summary>
        internal static int Coins(int coins, int hard) => hard == 0 ? coins * 3 / 4 : hard == 2 ? coins * 7 / 4 : coins;

        /// <summary>The colour of a wall in this room. Bright colours stay what they are.</summary>
        internal static string Tint(string hex, int room)
        {
            int t = Theme(room);
            if (t == 0 || hex.Length != 6) return hex;
            var c = Skins.Rgb(System.Convert.ToInt32(hex, 16));
            if (Mathf.Max(c.r, Mathf.Max(c.g, c.b)) - Mathf.Min(c.r, Mathf.Min(c.g, c.b)) > 0.275f) return hex;
            float k = (0.3f * c.r + 0.59f * c.g + 0.11f * c.b) / Tints[t].a;
            int One(float v) => Mathf.Clamp(Mathf.RoundToInt(v * k * 255f), 0, 255);
            return (One(Tints[t].r) << 16 | One(Tints[t].g) << 8 | One(Tints[t].b)).ToString("X6");
        }

        // ---- objects ----

        private static Vector3 World(float x, float y, float z) => Gym.Place + new Vector3(x, y, z);
        private static void Drop(GameObject g) { if (g != null) Object.Destroy(g); }

        /// <summary>A model in the room. lid = its part that moves.</summary>
        private static GameObject Put(string model, Vector3 at, Quaternion turn, float size, out Transform lid)
        {
            var parts = new Dictionary<char, Transform>();
            var pet = Beasts.Model(model);
            var g = Beasts.Build(model, pet != null && pet.Pivots.ContainsKey('h') ? "bh" : "b", parts);
            parts.TryGetValue('h', out lid);
            if (g == null) return null;
            g.transform.SetPositionAndRotation(at, turn);
            g.transform.localScale = Vector3.one * size;
            if (Gym.Root != null) g.transform.SetParent(Gym.Root, true);         // it goes with the room
            return g;
        }

        internal static GameObject Put(string model, Vector3 at, float yaw, float size) => Put(model, at, Quaternion.Euler(0f, yaw, 0f), size, out _);

        private static uint rs;                          // the same numbers on every machine
        private static float Rr() { rs = unchecked(rs * 1103515245u + 12345u); return ((rs >> 16) & 0x7fff) / 32768f; }

        // ---- traps ----

        private const int Spikes = 0, Axe = 1, Floor = 2, Pool = 3;
        private sealed class Trap { internal int Kind, Open; internal float X, Z, Wide, Phase, Since, In; internal GameObject Go; internal Transform Part; internal string Model; }
        private static readonly List<Trap> traps = new List<Trap>();
        private static int built;
        private static float born;

        private static bool Free(float x, float z, float wide)
        {
            foreach (var o in Gym.Obstacles) if (Mathf.Sqrt((x - o.x) * (x - o.x) + (z - o.y) * (z - o.y)) < o.z + wide + 0.7f) return false;
            foreach (var t in traps) if (Mathf.Sqrt((x - t.X) * (x - t.X) + (z - t.Z) * (z - t.Z)) < 5f) return false;
            return true;
        }

        /// <summary>A place for a chest, away from pillars and traps.</summary>
        internal static Vector3 Spot()
        {
            for (int i = 0; i < 40; i++)
            {
                float x = Random.Range(-12f, 12f), z = Random.Range(-10f, 10f);
                if (Free(x, z, 0.8f)) return new Vector3(x, 0f, z);
            }
            return new Vector3(0f, 0f, -14f);
        }

        /// <summary>The arena was just built.</summary>
        internal static void Build(int room)
        {
            Clear();
            built = room;
            born = Time.time;
            int theme = Theme(room);
            string pool = theme == Jungle ? "bpool" : theme == Ice ? "icepool" : "lavapool";
            rs = unchecked((uint)room * 7919u + 77u);
            int n = room < 2 || room >= Shop ? 0 : Mathf.Min(room % 3 == 0 ? 2 : 2 + room / 3, 8);
            for (int i = 0; i < n; i++)
            {
                int kind = theme != 0 && i % 3 == 0 ? Pool : (int)(Rr() * 3f);
                for (int k = 0; k < 30; k++)
                {
                    float x = Rr() * 34f - 17f, z = Rr() * 27f - 12f;
                    if (!Free(x, z, 1.6f)) continue;
                    var t = new Trap { Kind = kind, X = x, Z = z, Wide = kind == Pool ? 1.3f + Rr() * 0.7f : 1.35f };
                    t.Phase = Rr() * 4f;
                    t.Model = kind == Pool ? pool : kind == Spikes ? "spikes" : kind == Axe ? "axe" : "crack";
                    traps.Add(t);
                    Raise(t);
                    break;
                }
            }
            if (theme == 0 || room >= Shop) return;
            string low = theme == Jungle ? "fern" : theme == Ice ? "crystal" : "lavarock", up = theme == Jungle ? "vine" : theme == Ice ? "icicles" : null;
            int many = Detail.Much(26);
            for (int i = 0; i < many; i++)               // along the walls, where nobody walks
            {
                float along = Rr() * 42f - 21f, off = 23.2f - Rr() * 0.8f, x = i % 3 == 0 ? along : i % 3 == 1 ? off : -off, z = i % 3 == 0 ? off : along;
                if (i % 3 == 0 ? Mathf.Abs(Mathf.Abs(x) - 12f) < 2.6f || Mathf.Abs(x) < 2.6f : Mathf.Abs(z - 6f) < 2.6f) continue;       // not in front of a gate
                Put(low, World(x, 0f, z), Rr() * 360f, 0.8f + Rr() * 0.9f);
                if (up != null && i % 2 == 0) Put(up, World(Rr() * 40f - 20f, 11f, Rr() * 40f - 20f), Rr() * 360f, 0.9f + Rr() * 0.6f);
            }
        }

        private static void Raise(Trap t)
        {
            Drop(t.Go);
            t.Go = Put(t.Model, World(t.X, t.Kind == Axe ? 10.8f : 0.02f, t.Z), Quaternion.identity, t.Kind == Axe ? 1f : t.Wide, out t.Part);
        }

        private static float Flat(Trap t, Vector3 me) => Mathf.Sqrt((me.x - t.X) * (me.x - t.X) + (me.z - t.Z) * (me.z - t.Z));

        private static void TrapTick(Trap t, Vector3 me, int hurt, float dt)
        {
            float now = Time.time;
            Vector3 real = Gym.Place + me;
            if (t.Kind == Spikes)
            {
                float c = Mathf.Repeat(now + t.Phase, 4f);
                float up = c < 2.4f ? -1.05f : c < 3.2f ? -0.85f + 0.06f * Mathf.Sin(c * 60f) : c < 3.3f ? Mathf.Lerp(-0.85f, 0f, (c - 3.2f) / 0.1f) : c < 3.8f ? 0f : Mathf.Lerp(0f, -1.05f, (c - 3.8f) / 0.2f);
                if (t.Part != null) t.Part.localPosition = new Vector3(0f, up, 0f);
                bool sharp = c >= 3.2f && c < 3.8f;
                if (sharp && t.Open == 0) Sfx.Play("spikes", World(t.X, 0f, t.Z), 0.5f, 4f, 1.5f);
                t.Open = sharp ? 1 : 0;
                if (sharp && Mathf.Abs(me.x - t.X) < t.Wide && Mathf.Abs(me.z - t.Z) < t.Wide && me.y < 2.8f) Dungeon.HitMe(hurt, real);
            }
            else if (t.Kind == Axe)
            {
                float a = 42f * Mathf.Sin((now + t.Phase) * 1.85f), before = 42f * Mathf.Sin((now + t.Phase - dt) * 1.85f), r = a * Mathf.Deg2Rad;
                if (t.Go != null) t.Go.transform.rotation = Quaternion.Euler(0f, 0f, a);
                var blade = new Vector3(t.X + Mathf.Sin(r) * 9.5f, 10.8f - Mathf.Cos(r) * 9.5f, t.Z);
                if (a > 0f != before > 0f) Sfx.Play("throw", Gym.Place + blade, 0.6f, 5f, 0.6f);
                float y = Mathf.Clamp(blade.y, me.y - 1.5f, me.y);
                if (Mathf.Abs(me.x - blade.x) < 1.05f && Mathf.Abs(y - blade.y) < 0.7f && Mathf.Abs(me.z - blade.z) < 0.35f) Dungeon.HitMe(hurt, real);
            }
            else if (t.Kind == Floor)
            {
                bool on = Flat(t, me) < t.Wide && me.y < 2.6f;
                if (t.Open == 0) { if (on) { t.Open = 1; t.Since = now; Sfx.Play("rumble", World(t.X, 0f, t.Z), 0.6f, 5f, 2f); } }
                else if (t.Open == 1)                    // it shakes: get off it
                {
                    if (t.Go != null) t.Go.transform.SetPositionAndRotation(World(t.X, 0.03f, t.Z) + Random.insideUnitSphere * 0.03f, Quaternion.Euler(Random.Range(-1.5f, 1.5f), 0f, Random.Range(-1.5f, 1.5f)));
                    if (now - t.Since < 0.9f) return;
                    t.Open = 2;
                    t.Since = now;
                    t.Model = "pit";
                    Raise(t);
                    Sfx.Play("break", World(t.X, 0f, t.Z), 0.9f, 6f, 0.7f);
                    for (int k = 0; k < Detail.Much(8); k++) Beasts.AddBit("brock", World(t.X + Random.Range(-1f, 1f), 0.3f, t.Z + Random.Range(-1f, 1f)), Vector3.up * 2f, 0.9f, 0.3f, 0.02f, true);
                }
                else
                {
                    if (on && Flat(t, me) < t.Wide * 0.85f)
                    {
                        Dungeon.HitMe(hurt, real);
                        Plugin.Show("You fell through the floor!");
                        Admin.Place(Gym.Place + Gym.Spot(0, Random.Range(0, 10)), true);
                    }
                    if (now - t.Since > 5f) { t.Open = 0; t.Model = "crack"; Raise(t); }
                }
            }
            else
            {
                t.In = Flat(t, me) < t.Wide && me.y < 2.4f ? t.In + dt : 0f;
                if (t.In > 0.35f) { t.In = 0f; Dungeon.HitMe(hurt, real); }
                if (Random.value < dt * 1.2f) Beasts.AddBit(Theme(built) == Jungle ? "bgoo" : Theme(built) == Ice ? "bfluff" : "bspark", World(t.X + Random.Range(-1f, 1f), 0.1f, t.Z + Random.Range(-1f, 1f)), Vector3.up * 1.2f, 0.9f, 0.15f, 0.05f, false);
            }
        }

        // ---- the chest ----

        private static int tier, chest;                  // chest: 0 none, 1 closed, 2 open
        private static Vector3 chestAt;
        private static GameObject chestGo;
        private static Transform chestLid;
        private static float chestSince;

        internal static void Chest(int kind, Vector3 local)
        {
            if (kind < 0 || kind > 2 || !Dungeon.Here) return;
            Drop(chestGo);
            tier = kind; chest = 1; chestAt = local; chestSince = Time.time;
            MakeChest();
            Sfx.Play("flagwin", Gym.Place + local, 0.8f, 12f, 1.3f);
            for (int i = 0; i < 6; i++) Beasts.AddBit("bspark", World(local.x, 0.8f, local.z), Random.insideUnitSphere + Vector3.up * 2f, 1f, 0.3f, 0.02f, true);
        }

        private static void MakeChest() => chestGo = Put(tier == 0 ? "chest" : tier == 1 ? "chest2" : "chest3", Gym.Place + chestAt, Quaternion.identity, 1.15f, out chestLid);

        private static void Loot()
        {
            int coins = Coins(Random.Range(new[] { 60, 150, 400 }[tier], new[] { 150, 350, 800 }[tier] + 1), Dungeon.Hard);
            if (Extra.Skill(Extra.Coins) >= 1) coins = coins * 3 / 2;
            Progress.Found(coins);
            string s = $"+{coins:N0} coins";
            for (int i = 0; i < (tier == 2 ? 2 : 1) + (Extra.Skill(Extra.Coins) >= 4 ? 1 : 0); i++)
            {
                float r = Random.value;
                if (r < 0.35f) { Arms.Find(Arms.Potion, 1); s += ", a potion"; }
                else if (r < 0.6f) { Arms.Find(Arms.Bombs, 2); s += ", 2 bombs"; }
                else if (r < 0.82f) { Arms.Find(Arms.Knives, 4); s += ", 4 throwing knives"; }
                else { Arms.Stronger(); s += ", strength: 25% more damage in this dungeon"; }
            }
            Plugin.Show("Treasure! " + s);
        }

        private static void ChestTick(PlayerManager pm, float dt)
        {
            if (chest == 0) return;
            if (chestGo == null) MakeChest();
            Vector3 at = Gym.Place + chestAt;
            if (chestLid != null) chestLid.localRotation = Quaternion.Euler(chest == 2 ? 105f * Mathf.SmoothStep(0f, 1f, (Time.time - chestSince) / 0.6f) : 0f, 0f, 0f);
            if (chest != 1) return;
            if (Random.value < 2.5f * dt) Beasts.AddBit("bspark", at + Vector3.up * 0.7f + Random.insideUnitSphere * 0.5f, Vector3.up * 0.6f, 0.8f, 0.12f, 0.02f, false);
            foreach (var hand in new[] { pm.leftHandAnchor, pm.rightHandAnchor })
            {
                if (chest != 1 || hand == null || Vector3.Distance(hand.position, at + Vector3.up * 0.4f) > 1.1f) continue;
                chest = 2;
                chestSince = Time.time;
                Sfx.Me("buy", 0.8f);
                for (int k = 0; k < Detail.Much(12); k++) Beasts.AddBit("bspark", at + Vector3.up * 0.6f, Random.insideUnitSphere * 2f + Vector3.up * 4f, 1.1f, 0.2f, 0.02f, true);
                Loot();
            }
        }

        // ---- the shop ----

        private const int Power = 10, Heart = 11, Bell = 12;
        private static int Cost(Ware w) => Extra.Skill(Extra.Coins) >= 3 ? w.Price * 4 / 5 : w.Price;
        private struct Ware { internal string Name, Model; internal int Price, What, N; internal float Size; }
        private static readonly Ware[] wares =
        {
            new Ware { Name = "Potion: 2 health when you drink it", Model = "potion", Price = 200, What = Arms.Potion, N = 1, Size = 2.2f },
            new Ware { Name = "2 bombs", Model = "bomb", Price = 250, What = Arms.Bombs, N = 2, Size = 1.8f },
            new Ware { Name = "5 throwing knives", Model = "knife", Price = 150, What = Arms.Knives, N = 5, Size = 1.8f },
            new Ware { Name = "Strength: 25% more damage in this dungeon", Model = "power", Price = 600, What = Power, Size = 1.7f },
            new Ware { Name = "A heart for the team", Model = "heartgem", Price = 800, What = Heart, Size = 1.7f },
            new Ware { Name = "Ring the bell: the next room", Model = "bell", What = Bell, Size = 1.3f }
        };
        private static readonly GameObject[] stands = new GameObject[6], goods = new GameObject[6];
        private static GameObject seller;
        private static int nearOne = -1;
        private static bool rung;
        private static readonly bool[] pulled = new bool[2];
        private static float said, nod;

        private static void ShopGone()
        {
            for (int i = 0; i < wares.Length; i++) { Drop(stands[i]); Drop(goods[i]); stands[i] = goods[i] = null; }
            Drop(seller);
            seller = null;
            nearOne = -1;
            rung = false;
        }

        private static Vector3 Shelf(int i) => World(-10f + i * 4f, 0f, 2f);

        private static void ShopTick(PlayerManager pm)
        {
            float t = Time.time;
            if (seller == null)
            {
                ShopGone();
                for (int i = 0; i < wares.Length; i++) { stands[i] = Put("stand", Shelf(i), 0f, 1f); goods[i] = Put(wares[i].Model, Shelf(i) + Vector3.up * 1.35f, 0f, wares[i].Size); }
                seller = Put("merchant", World(0f, 0f, 5f), 0f, 1.1f);
                if (seller == null) return;
                Sfx.Play("buy", World(0f, 1f, 5f), 0.7f, 10f, 0.8f);
            }
            Vector3 to = World(0f, 0f, 5f) - pm.centerEyeAnchor.transform.position;
            seller.transform.SetPositionAndRotation(World(0f, 0.03f * Mathf.Abs(Mathf.Sin(t * 2f)), 5f), Quaternion.Euler(t < nod ? 14f * Mathf.Sin((nod - t) * 9f) : 0f, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 0f));
            var pull = new[] { !AoQMM.ModMenu.IsOpen && OVRInput.Get(Raw.LIndexTrigger), !AoQMM.ModMenu.IsOpen && OVRInput.Get(Raw.RIndexTrigger) };
            int close = -1;
            for (int i = 0; i < wares.Length; i++)
            {
                if (goods[i] != null) goods[i].transform.SetPositionAndRotation(Shelf(i) + Vector3.up * (1.35f + 0.04f * Mathf.Sin(t * 2f + i)), Quaternion.Euler(0f, t * 40f % 360f, 0f));
                for (int k = 0; k < 2; k++)
                {
                    var hand = k == 0 ? pm.leftHandAnchor : pm.rightHandAnchor;
                    if (hand == null || Vector3.Distance(hand.position, Shelf(i) + Vector3.up * 1.3f) > 0.75f) continue;
                    close = i;
                    if (pull[k] && !pulled[k]) Buy(wares[i]);
                }
            }
            pulled[0] = pull[0];
            pulled[1] = pull[1];
            if (close >= 0 && (close != nearOne || t > said))
            {
                said = t + 4f;
                Plugin.Show(wares[close].Price > 0 ? $"{wares[close].Name}: {Cost(wares[close]):N0} coins. Trigger = buy" : wares[close].Name + ". Trigger = ring");
            }
            nearOne = close;
        }

        private static void Buy(Ware w)
        {
            said = Time.time + 3f;                       // the answer stays readable
            if (w.What < Power && !Arms.Room(w.What)) { Plugin.Show("You can't carry more of those"); return; }
            if (w.What == Bell && rung) { Plugin.Show("You rang it already. The others have to ring it too"); return; }
            if (w.Price > 0 && Progress.Get("coins") < Cost(w)) { Plugin.Show($"You have {Progress.Get("coins"):N0} coins, it costs {Cost(w):N0}"); return; }
            if (w.Price > 0 && !Progress.Spend(Cost(w))) return;
            nod = Time.time + 1f;
            Sfx.Me(w.What == Bell ? "tink" : "buy", 0.8f);
            if (w.What < Power) { Arms.Find(w.What, w.N); Plugin.Show("Bought: " + w.Name); }
            else if (w.What == Power) { Arms.Stronger(); Plugin.Show("You feel strong: 25% more damage"); }
            else { if (w.What == Bell) rung = true; Dungeon.Ask(w.What - Power); }
        }

        // ---- every frame ----

        internal static void Clear()
        {
            foreach (var t in traps) Drop(t.Go);
            traps.Clear();
            Drop(chestGo);
            chestGo = null;
            chest = 0;
            ShopGone();
        }

        /// <summary>phase: 0 fighting, 1 a break, 3 the shop.</summary>
        internal static void Tick(float dt, int phase)
        {
            var pm = PlayerManager.instance;
            bool have = pm != null && pm.centerEyeAnchor != null && Gym.Inside;
            if (phase == 3 && built >= Shop) { if (have) ShopTick(pm); }
            else if (seller != null) ShopGone();
            if (!have) return;
            ChestTick(pm, dt);
            Vector3 me = pm.centerEyeAnchor.transform.position - Gym.Place;
            if (phase != 0 || Time.time - born < 3f) me.y = 50f;         // they move, but nobody is hit right at the start
            int hurt = Dungeon.Hard == 2 ? 2 : 1;
            foreach (var t in traps)
            {
                if (t.Go == null) Raise(t);
                if (t.Go != null) TrapTick(t, me, hurt, dt);
            }
        }
    }
}
