// The dungeon: a game for everyone together. Each round is a new room full of monsters, and every third room has a mini boss:
// the Goblin Chief, the Bone Knight or the Slime King. You fight on foot, with your blades or with weapons bought for the dungeon (Arms.cs).
// Everyone has health; when it is gone you go back to the door and the team loses a heart. A dead monster's attack is gone with it, and a cut
// interrupts a small monster. The host moves the monsters and counts; everyone's own game says whether they were hit. The rooms are in art/dungeon.txt.
using System;
using System.Collections.Generic;
using AoQShared;
using Photon.Pun;
using UnityEngine;
using Object = UnityEngine.Object;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using PunPlayer = Photon.Realtime.Player;

namespace DoggoLeveling
{
    internal static class Dungeon
    {
        private const int Goblin = 0, Skeleton = 1, Chief = 2, Knight = 3, Slime = 4, Mage = 5, King = 6, Slimelet = 7, Dragon = 8, Zombie = 9, Types = 10;
        internal const int Most = 16, Slowed = 1, Stunned = 2, Burning = 4, Poisoned = 8;
        private const int Quietly = 16;                  // fire and poison: they don't break off an attack
        private const int Each = 8;                      // numbers for each monster in the message: id, type, x, z, yaw, health, most health, slowed or stunned
        internal const string RoomKey = "dgRoom";
        private static readonly string[] ModelOf = { "goblin", "skeleton", "chief", "knight", "slime", "mage", "slime", "slime", "dragon", "zombie" };
        private static readonly string[] NameOf = { "goblin", "skeleton", "Goblin Chief", "Bone Knight", "slime", "mage", "Slime King", "small slime", "Dragon", "zombie" };
        private static readonly float[] SizeOf = { 1f, 1f, 2.8f, 2.4f, 1.3f, 1f, 4.2f, 0.7f, 2.5f, 1f }, TallOf = { 1.15f, 1.8f, 3.2f, 4.3f, 1f, 2f, 3.2f, 0.6f, 5f, 1.75f }, WideOf = { 0.45f, 0.5f, 1.2f, 1.2f, 0.6f, 0.5f, 2f, 0.35f, 2f, 0.45f };
        private static readonly int[] HealthOf = { 260, 380, 4500, 5500, 340, 420, 5000, 120, 9000, 300 };
        // Where they come in at the graveyard, and the part it is in: 0 where you start, 1 the back on the left, 2 the back on the right.
        private static readonly float[,] Graves = { { -22f, -13f, 0f }, { 22f, -13f, 0f }, { -12f, 22f, 1f }, { -22f, 6f, 1f }, { 12f, 22f, 2f }, { 22f, 6f, 2f } };
        private static readonly Vector2[] Doors = { new Vector2(-12f, -6f), new Vector2(12f, -6f), new Vector2(0f, 8f) };         // between 0 and 1, 0 and 2, 1 and 2
        private static readonly Vector3 GemAt = new Vector3(0f, 1.4f, -11f);
        private const int LastWave = 12, MostGem = 60;           // of the castle
        /// <summary>0 = the dungeon, 1 = zombies, 2 = protect the castle: the same monsters in another place, with waves instead of rooms.</summary>
        private static int Mode => Gym.Kind == "zombies" ? 1 : Gym.Kind == "castle" ? 2 : 0;
        /// <summary>Zombies: my points in this game.</summary>
        internal static int Cash { get; private set; }
        internal static bool Pay(int n) { if (Cash < n) return false; Cash -= n; return true; }
        private static readonly float[,] Gates = { { -12f, 22f }, { 0f, 22f }, { 12f, 22f }, { -22f, 6f }, { 22f, 6f } };

        // What the host knows. State: 0 walks, 1 stands and strikes, 2 charges or jumps.
        private sealed class Mon { internal int Id, Type, Hp, Max, State, Quarters; internal float X, Z, Yaw, Gx, Gz, Run, Next, Until, Slow, Stun, Struck = -99f, Blink, Burn, Poison, Dot; internal int Turn; }
        private static readonly List<Mon> mons = new List<Mon>();
        internal static readonly string[] HardNames = { "Easy", "Normal", "Nightmare" };
        private static int hard = 1, seenHard = 1;
        private static bool shopAfter;
        private static readonly HashSet<int> bells = new HashSet<int>();
        private static float nextRegen;
        /// <summary>What the host picked for the next one: 0 easy, 1 normal, 2 nightmare.</summary>
        internal static int NextHard { get { int h = Progress.Get("dg_hard"); return h > 0 && h < 4 ? h - 1 : 1; } set { Progress.Put("dg_hard", Mathf.Clamp(value, 0, 2) + 1); } }
        internal static int Hard => on ? hard : seenPhase == 2 ? NextHard : seenHard;
        private static bool on;
        private static int room, hearts, mostHearts, toSpawn, phase, nextId = 1, crowd = 1;
        private static float nextSpawn, nextSend, nextFull, nextRoom, heard, nextShot;

        // What everyone sees.
        internal sealed class View
        {
            internal int Id, Type, Kind, Flags, Left;
            internal float X, Z, Yaw, Sx, Sz, Syaw, Hp, Seen, Strike = -99f, Dead, Flash = -99f, Told = -99f, ThrownAt;
            internal GameObject Go;
            internal readonly Dictionary<char, Transform> Part = new Dictionary<char, Transform>();
            internal Vector3 Feet => World(Sx, 0f, Sz);
            internal float Tall => TallOf[Type];
            internal float Wide => WideOf[Type];
            internal bool Stands => Hp > 0f && Dead <= 0f;
        }
        internal static readonly List<View> Views = new List<View>();
        private static int seenRoom, seenHearts, seenLeft, seenPhase = 2, myHealth;
        private static float mySafe, nextFlush;
        private static readonly Dictionary<int, int[]> pending = new Dictionary<int, int[]>();        // what I hit since the last message: how much, and what it does

        internal static bool On => on;
        /// <summary>I am in the dungeon.</summary>
        internal static bool Fight => Here && Gym.Inside;
        internal static int MostHealth => 3 + Arms.Armour + (Arms.Class == Arms.Knight ? 1 : 0) + Extra.MoreHealth;
        internal static int Health => myHealth;
        private static int Me => PhotonNetwork.InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : 1;
        internal static bool Here => Gym.Here && Gym.Fights;
        private static bool BossRoom(int n) => n % (Mode == 1 ? 5 : Mode == 2 ? 4 : 3) == 0;
        private static bool IsBoss(int type) => type == Chief || type == Knight || type == King || type == Dragon;
        private static int BossOf(int n) => Mode != 0 ? Mode == 2 && n >= LastWave ? Dragon : new[] { Chief, Knight, King }[(n / (Mode == 1 ? 5 : 4) - 1) % 3] : n == Rooms.Last ? Dragon : new[] { Chief, Knight, King }[(n / 3 - 1) % 3];
        private static Vector3 World(float x, float y, float z) => Gym.Place + new Vector3(x, y, z);
        private static int ShownRoom => on ? room : seenRoom;

        internal static string Status()
        {
            if (seenPhase == 2 && !on) return "The dungeon is closed. Start it in the menu: Play.";
            if (Mode == 1) return $"Zombies, wave {ShownRoom}. {seenLeft} left. The team has {seenHearts} heart{(seenHearts == 1 ? "" : "s")}. Your health: {myHealth} of {MostHealth}. Your points: {Cash:N0}";
            if (Mode == 2) return $"Protect the castle, wave {ShownRoom} of {LastWave}. {seenLeft} monsters left. The crystal: {seenHearts} of {MostGem}. Your health: {myHealth} of {MostHealth}";
            if (seenPhase == 3) return $"The shop. Room {ShownRoom + 1} comes next. The team has {seenHearts} heart{(seenHearts == 1 ? "" : "s")}";
            return $"{HardNames[Hard]}. Room {ShownRoom}{(BossRoom(ShownRoom) ? " (mini boss)" : "")}. {seenLeft} monster{(seenLeft == 1 ? "" : "s")} left. The team has {seenHearts} heart{(seenHearts == 1 ? "" : "s")}. Your health: {myHealth} of {MostHealth}";
        }

        private static void Gone(View v) { Beasts.Stop(v.Id); if (v.Go != null) Object.Destroy(v.Go); v.Go = null; }

        /// <summary>The room is rebuilt or gone: its monsters too.</summary>
        internal static void Clear()
        {
            foreach (var v in Views) Gone(v);
            Views.Clear();
            pending.Clear();
            seenPhase = 2;
            for (int i = 0; i < Pots; i++) potGo[i] = null;      // they went with the level
            potsRoom = -1; potsLeft = 0;
            Arms.Clear();
        }

        /// <summary>The host is gone and I am the new one: their game is over.</summary>
        internal static void Left()
        {
            if (on || seenPhase == 2) return;
            foreach (var v in Views) Gone(v);
            Views.Clear();
            seenPhase = 2;
            seenRoom = 0;
            Link.SendOwn("dunover", 0);
        }

        /// <summary>Other graphics: they are built again.</summary>
        internal static void Rebuild() { foreach (var v in Views) if (v.Go != null) { Object.Destroy(v.Go); v.Go = null; } }

        // ---- the host ----

        private static void Send(bool sure)
        {
            var f = new float[mons.Count * Each];
            int n = 0;
            float now = Time.time;
            foreach (var m in mons)
            {
                f[n++] = m.Id; f[n++] = m.Type; f[n++] = m.X; f[n++] = m.Z; f[n++] = m.Yaw; f[n++] = m.Hp; f[n++] = m.Max;
                f[n++] = (now < m.Slow ? Slowed : 0) | (now < m.Stun ? Stunned : 0) | (now < m.Burn ? Burning : 0) | (now < m.Poison ? Poisoned : 0);
            }
            nextSend = now + 0.15f;
            if (now > nextFull) { nextFull = now + 2f; sure = true; }
            heard = now;
            int left = toSpawn + mons.Count;
            seenHard = hard;
            if (sure) Link.SendOwn("dun", room, hearts, left, phase + 10 * hard, f); else Link.SendFast("dun", room, hearts, left, phase + 10 * hard, f);
            Heard(room, hearts, left, phase, f);
        }

        private static bool Fine(float v) => v > -1e9f && v < 1e9f;

        /// <summary>What the host says is in the room now.</summary>
        private static void Heard(int nowRoom, int nowHearts, int left, int nowPhase, float[] f)
        {
            seenRoom = nowRoom; seenHearts = nowHearts; seenLeft = left; seenPhase = nowPhase;
            foreach (var v in Views) v.Hp = -1f;
            for (int k = 0; k + Each <= f.Length; k += Each)
            {
                bool fine = true;
                for (int i = 0; i < Each; i++) fine &= Fine(f[k + i]);
                if (!fine) continue;
                int id = (int)f[k], type = (int)f[k + 1];
                if (id <= 0 || type < 0 || type >= Types || Mathf.Abs(f[k + 2]) > 30f || Mathf.Abs(f[k + 3]) > 30f || f[k + 6] < 1f) continue;
                var v = Views.Find(x => x.Id == id);
                if (v == null)
                {
                    if (Views.Count >= Most) continue;
                    v = new View { Id = id, Sx = f[k + 2], Sz = f[k + 3], Syaw = f[k + 4] };
                    Views.Add(v);
                }
                if (Mathf.Abs(f[k + 2] - v.Sx) + Mathf.Abs(f[k + 3] - v.Sz) > 9f) { v.Sx = f[k + 2]; v.Sz = f[k + 3]; }         // a mage that went somewhere else
                v.Type = type; v.X = f[k + 2]; v.Z = f[k + 3]; v.Yaw = f[k + 4]; v.Hp = f[k + 5]; v.Flags = (int)f[k + 7]; v.Seen = Time.time;
                if (Time.time - v.Told > 0.5f) v.Left = (int)f[k + 5];       // what I hit myself just now may not be in it yet
            }
        }

        private static Mon Spawn(int type, float x, float z)
        {
            if (mons.Count >= Most) return null;
            float tier = Waves.Health(Mode, room, crowd, IsBoss(type));
            int hp = Mathf.RoundToInt(HealthOf[type] * tier * (hard == 0 ? 0.7f : hard == 2 ? 1.6f : 1f));
            var m = new Mon { Id = nextId++, Type = type, Hp = hp, Max = hp, X = x, Z = z, Yaw = 180f, Next = Time.time + 1.5f + UnityEngine.Random.Range(0f, 0.6f) };
            mons.Add(m);
            return m;
        }

        private static void StartRoom(int n)
        {
            room = n;
            phase = 0;
            mons.Clear();
            int how = Mode;
            if (how == 0)
            {
                PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable { { RoomKey, room } });
                if (Fight) Gym.GoTo(Gym.Spot(0, Me % 10));       // a new room: back to the door
            }
            bool boss = BossRoom(n);
            toSpawn = Waves.Count(how, n, crowd, boss);
            string news = Waves.News(how, n);
            nextSpawn = Time.time + 4f;
            if (boss) Spawn(BossOf(n), how == 1 ? 21f : 0f, how == 1 ? -13f : 14f);
            Link.Announce(how != 0 ? boss ? $"Wave {n}, and the {NameOf[BossOf(n)]} comes too!" : news.Length > 0 ? $"Wave {n}: {news}!" : $"Wave {n}!" : boss ? $"Room {n}: the {NameOf[BossOf(n)]} is waiting for you!" : n % 5 == 1 && n > 1 ? $"Room {n}. Welcome to {Rooms.Name(n)}!" : $"Room {n}. They are coming!");
            Send(true);
        }

        /// <summary>The merchant comes: everyone can buy something, and rings the bell when ready.</summary>
        private static void StartShop()
        {
            phase = 3;
            bells.Clear();
            nextRoom = Time.time + 45f;
            PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable { { RoomKey, Rooms.Shop + room } });
            if (Fight) Gym.GoTo(Gym.Spot(0, Me % 10));
            Link.Announce("The merchant is here! Hold your hand at something and pull the trigger. Ring the bell when you are ready");
            Send(true);
        }

        /// <summary>From the shop: 1 = a heart for the team, 2 = the bell.</summary>
        internal static void Ask(int what) { if (Games.Host) Hears(Me, what); else Link.SendOwn("dunbuy", what); }

        private static void Hears(int who, int what)
        {
            if (!on || phase != 3) return;
            if (what == 1) { hearts++; Link.Announce($"{Games.Name(who)} bought a heart for the team! {hearts} hearts"); Send(true); }
            if (what != 2 || !bells.Add(who)) return;
            int inside = 0;
            foreach (var kv in Games.Places())
            {
                var one = PhotonNetwork.CurrentRoom.GetPlayer(kv.Key);
                if (one != null && Frost.Sees(one) && Gym.Contains(kv.Value)) inside++;
            }
            if (bells.Count >= inside) nextRoom = Time.time + 1f; else Link.Announce($"{Games.Name(who)} is ready ({bells.Count} of {inside})");
        }

        internal static void Begin(int players)
        {
            on = true;
            hard = NextHard;
            crowd = Mathf.Max(1, players);
            hearts = Mathf.Min(2 + crowd, 8);
            hearts = Mathf.Max(1, hearts + (hard == 0 ? 2 : hard == 2 ? -1 : 0));
            if (Mode == 1) { hearts++; Gym.PutRoom(0); }           // all doors are closed again
            if (Mode == 2) hearts = MostGem;
            mostHearts = hearts + 2;
            Cash = 0;
            nextId = 1;
            myHealth = 0;
            Arms.NewGame();
            StartRoom(1);
        }

        internal static void End()
        {
            if (!on) return;
            on = false;
            phase = 2;
            mons.Clear();
            toSpawn = 0;
            if (PhotonNetwork.InRoom) Send(true);
        }

        private static void Attack(Mon m, int kind, Vector3 from, Vector3 to)
        {
            m.Struck = Time.time;
            Link.SendOwn("dunatk", m.Id, kind, from, to);
            Show(m.Id, kind, from, to);
        }

        private static void StopIt(Mon m) { if (Time.time - m.Struck < 2.5f) Link.SendOwn("dunstop", m.Id); Beasts.Stop(m.Id); }

        private static void LoseHeart(int who)
        {
            if (!on || phase != 0 || Mode == 2) return;  // at the castle only the crystal counts
            hearts--;
            Link.Announce(hearts > 0 ? $"{Games.Name(who)} is down! {hearts} heart{(hearts == 1 ? "" : "s")} left" : $"{Games.Name(who)} is down. No hearts left!");
            Send(true);
        }

        private static void Damage(int id, int amount, int effect)
        {
            var m = mons.Find(x => x.Id == id);
            if (m == null || !on) return;
            float now = Time.time;
            bool boss = IsBoss(m.Type);
            m.Hp = amount >= m.Hp ? 0 : m.Hp - Mathf.Max(1, amount);
            if (m.Hp <= 0)
            {
                StopIt(m);                               // what it was about to do does not happen any more
                mons.Remove(m);
                if (m.Type == Dragon) { mons.Clear(); toSpawn = 0; }
                if (boss) Link.Announce($"The {NameOf[m.Type]} is beaten!");
                if (m.Type == Slime)
                    for (int k = -1; k <= 1; k += 2) { var small = Spawn(Slimelet, m.X + k * 0.8f, m.Z); if (small != null) small.Next = now + 0.8f; }
                Send(true);
                return;
            }
            if ((effect & Burning) != 0) m.Burn = now + 3f;
            if ((effect & Poisoned) != 0) m.Poison = now + 5f;
            if ((effect & Slowed) != 0) m.Slow = now + (boss ? 1.5f : 3f);
            if (boss)                                    // every quarter of its health it needs a moment
            {
                int q = 3 - (int)((long)m.Hp * 4 / m.Max);
                if (q > m.Quarters)
                {
                    m.Quarters = q;
                    StopIt(m);
                    m.State = 0;
                    m.Stun = now + 2.2f;
                    m.Next = now + 3f;
                    Link.Announce($"The {NameOf[m.Type]} is dizzy! Now!");
                    if (m.Type == Dragon) for (int k = -1; k <= 1; k += 2) Spawn(Goblin, k * 12f, 20f);
                    if (m.Type == King) for (int k = -1; k <= 1; k += 2) Spawn(Slimelet, m.X + k * 2.6f, m.Z);
                }
            }
            else if ((effect & Quietly) == 0)            // a hit breaks off what a small one is doing
            {
                if (m.State != 0 || now - m.Struck < 1.2f) StopIt(m);
                m.State = 1;
                m.Until = now + 0.4f;
                m.Next = Mathf.Max(m.Next, now + 0.8f);
                if ((effect & Stunned) != 0) { m.Stun = now + 1.3f; m.Next = Mathf.Max(m.Next, now + 1.8f); }
            }
            Send(true);
        }

        /// <summary>Every frame, for the host. False = the dungeon is over.</summary>
        internal static bool HostTick(float dt)
        {
            float now = Time.time;
            if (!on || !Here) return false;
            if (hearts <= 0)
            {
                Link.Announce(Mode == 1 ? $"The zombies won. You got to wave {room}" : Mode == 2 ? $"The crystal is broken! You got to wave {room}" : $"The dungeon won. You got to room {room}");
                Link.SendOwn("dunover", room);
                return false;
            }
            var at = new List<Vector3>();                // who is in the room
            foreach (var kv in Games.Places())
            {
                var who = PhotonNetwork.CurrentRoom.GetPlayer(kv.Key);
                if (who != null && Frost.Sees(who) && Gym.Contains(kv.Value)) at.Add(kv.Value - Gym.Place);
            }
            if (at.Count == 0) return true;              // nobody is in yet
            int how = Mode;
            if (phase == 1 && (how == 0 && room >= Rooms.Last || how == 2 && room >= LastWave)) return now < nextRoom;         // the dragon is beaten: that was it
            if (phase != 0)
            {
                if (now > nextRoom) { if (phase == 1 && shopAfter) StartShop(); else StartRoom(room + 1); }
                else if (now > nextSend) Send(false);
                return true;
            }
            foreach (var m in mons.ToArray())            // fire and poison go on by themselves
            {
                if (now < m.Dot || now >= m.Burn && now >= m.Poison) continue;
                m.Dot = now + 0.5f;
                Damage(m.Id, (now < m.Burn ? 45 : 0) + (now < m.Poison ? 30 : 0), Quietly);
            }
            if (toSpawn > 0 && now > nextSpawn && mons.Count < Waves.AtOnce(how, room, crowd, BossRoom(room)))
            {
                int g = UnityEngine.Random.Range(0, 5);
                float r = UnityEngine.Random.value;
                nextSpawn = now + Waves.Gap(how, room);
                int kind = Waves.Kind(how, room, r, Goblin, Skeleton, Slime, Mage, Zombie);
                toSpawn--;
                if (how == 1)                            // only where someone can get to them
                {
                    int doors = Gym.BuiltRoom, from = 0;
                    for (int tries = 0; tries < 20; tries++)
                    {
                        from = UnityEngine.Random.Range(0, 6);
                        int part = (int)Graves[from, 2];
                        if (part == 0 || (doors >> (part - 1) & 1) == 1 || (doors & 4) != 0 && (doors & 3) != 0) break;
                        from = 0;
                    }
                    Spawn(kind, Graves[from, 0] + UnityEngine.Random.Range(-0.8f, 0.8f), Graves[from, 1] + UnityEngine.Random.Range(-0.8f, 0.8f));
                }
                else Spawn(kind, Gates[g, 0] + UnityEngine.Random.Range(-1f, 1f), Gates[g, 1] + UnityEngine.Random.Range(-0.5f, 0.5f));
            }
            if (toSpawn == 0 && mons.Count == 0)
            {
                bool boss = BossRoom(room);
                phase = 1;
                shopAfter = how == 0 && boss && room < Rooms.Last;
                int chest = how != 0 ? -1 : boss ? 2 : room == 2 || UnityEngine.Random.value < 0.45f ? room >= 7 && UnityEngine.Random.value < 0.5f ? 1 : 0 : -1;
                nextRoom = now + (chest >= 0 ? 13f : 7f);
                if (chest >= 0) { var spot = Rooms.Spot(); Link.SendOwn("dunchest", chest, spot); Rooms.Chest(chest, spot); }
                if (boss && hearts < mostHearts) hearts++;
                if (how == 2) hearts = Mathf.Min(MostGem, hearts + 6);
                Link.Announce(how == 2 && room >= LastWave ? $"The castle is safe! You held out for all {LastWave} waves!" : how != 0 ? $"Wave {room} is over. The next one comes in 7 seconds" : room >= Rooms.Last ? $"The dragon is dead! You beat the whole dungeon on {HardNames[hard]}!" : boss ? $"Room {room} cleared! A heart back, and a treasure" : chest >= 0 ? $"Room {room} cleared! There is a treasure chest. Touch it" : $"Room {room} cleared! The next door opens...");
                Link.SendOwn("dunclear", room, boss);
                Cleared(room, boss);
                Send(true);
                return true;
            }
            int busy = 0;
            foreach (var one in mons) if (!IsBoss(one.Type) && one.State != 0 && now - one.Struck < 1f) busy++;
            bool may = busy < Waves.Together(how, room, crowd);
            float rest = Waves.Rest(how, room), quick = Waves.Quick(how, room);                 // not all of them at the same time
            var obs = Gym.Obstacles;
            for (int i = 0; i < mons.Count; i++)
            {
                var m = mons[i];
                int t = 0;
                for (int k = 1; k < at.Count; k++) if (Far(at[k], m) < Far(at[t], m)) t = k;
                Vector3 aim = at[t];
                bool gem = how == 2 && Far(aim, m) > 5.5f * 5.5f;
                if (gem) aim = GemAt;
                float dx = aim.x - m.X, dz = aim.z - m.Z, d = Mathf.Sqrt(dx * dx + dz * dz), speed = 0f, wx = 0f, wz = 0f;
                if (d > 0.01f) { wx = dx / d; wz = dz / d; }
                Vector3 me = new Vector3(m.X, 0f, m.Z), you = new Vector3(aim.x, 0f, aim.z), face = new Vector3(aim.x, aim.y - 0.3f, aim.z);
                if (how == 1) Route(m, aim, ref wx, ref wz, ref d);
                Vector3 way = new Vector3(wx, 0f, wz);
                if (m.State != 0 && now > m.Until) m.State = 0;
                if (now < m.Stun) speed = 0f;
                else if (m.State == 2) { wx = m.Gx; wz = m.Gz; speed = m.Run; }
                else if (m.State == 0 && gem)
                {
                    m.Yaw = Mathf.Atan2(wx, wz) * Mathf.Rad2Deg;
                    speed = d < 2.5f + WideOf[m.Type] ? 0f : IsBoss(m.Type) ? 2.4f : 3f;
                    if (speed <= 0f && now > m.Next)
                    {
                        m.Next = now + 3.8f; m.State = 1; m.Until = now + 1f;
                        Attack(m, 14, me, new Vector3(0f, 0f, -11f));
                        hearts -= Waves.GemLoss(room, IsBoss(m.Type));
                        Send(true);
                    }
                }
                else if (m.State == 0)
                {
                    m.Yaw = Mathf.Atan2(wx, wz) * Mathf.Rad2Deg;
                    bool ready = now > m.Next;
                    if (m.Type == Zombie)                // slow at first. Later ones run
                    {
                        speed = d < 1.4f ? 0f : Waves.ZombieSpeed(room, m.Id);
                        if (d < 1.8f && ready && may) { m.Next = now + 0.9f + 0.9f * rest; m.State = 1; m.Until = now + 0.9f; Attack(m, 0, me, me + way); may = false; }
                    }
                    else if (m.Type == Goblin)
                    {
                        speed = d < 1.5f ? 0f : Mathf.Min(4.4f + 0.1f * room, 6.2f);
                        if (d < 1.9f && ready && may) { m.Next = now + 0.9f + rest; m.State = 1; m.Until = now + 0.9f; Attack(m, 0, me, me + way); may = false; }
                        else if (d < 3f && !may) speed = 0f;
                    }
                    else if (m.Type == Skeleton)
                    {
                        speed = d > 13f ? 3f : d < 6f ? -2.5f : 0f;
                        if (ready && d < 20f && now > nextShot) { nextShot = now + 0.7f * rest; m.Next = now + 0.6f + (2.6f + UnityEngine.Random.value) * rest; m.State = 1; m.Until = now + 0.6f; Attack(m, 1, me + Vector3.up * 1.5f, face); }
                    }
                    else if (m.Type == Slime || m.Type == Slimelet)      // it hops, and jumps at you
                    {
                        speed = m.Type == Slime ? 2.6f : 3.6f;
                        if (d < 6f && ready && may)
                        {
                            float far = Mathf.Min(d, 5f);
                            m.Next = now + 0.8f + 2.2f * rest; m.State = 2; m.Until = now + 0.75f; m.Gx = wx; m.Gz = wz; m.Run = far / 0.75f;
                            Attack(m, 6, me, me + way * far);
                            may = false;
                        }
                    }
                    else if (m.Type == Mage)
                    {
                        speed = d > 15f ? 2.4f : d < 8f ? -2.2f : 0f;
                        if (d < 4f && now > m.Blink)     // too close: it is somewhere else
                        {
                            m.Blink = now + 6f;
                            float a = UnityEngine.Random.Range(0f, 2f * Mathf.PI);
                            var to = new Vector3(Mathf.Clamp(at[t].x + Mathf.Sin(a) * 12f, -21f, 21f), 0f, Mathf.Clamp(at[t].z + Mathf.Cos(a) * 12f, -21f, 21f));
                            Attack(m, 9, me, to);
                            m.X = to.x; m.Z = to.z;
                        }
                        else if (ready && d < 22f && now > nextShot) { nextShot = now + 0.7f * rest; m.Next = now + 1f + (3f + UnityEngine.Random.value) * rest; m.State = 1; m.Until = now + 1f; Attack(m, 7, me, you); }
                    }
                    else if (m.Type == Chief)
                    {
                        speed = 3.4f;
                        if (ready)
                        {
                            if (d < 6f) { m.Next = now + 3.2f; m.State = 1; m.Until = now + 1.6f; Attack(m, 2, me, me + way * Mathf.Min(d, 3f)); }
                            else
                            {
                                float far = Mathf.Min(d + 4f, 18f);
                                m.Next = now + 4.5f; m.State = 2; m.Run = 14f; m.Until = now + far / 14f; m.Gx = wx; m.Gz = wz;
                                Attack(m, 3, me, me + way * far);
                            }
                        }
                    }
                    else if (m.Type == Knight)
                    {
                        speed = 3.1f;
                        if (ready)
                        {
                            if (d < 5f) { m.Next = now + 3f; m.State = 1; m.Until = now + 1.5f; Attack(m, 4, me, you); }
                            else { m.Next = now + 3.8f; m.State = 1; m.Until = now + 0.7f; Attack(m, 5, me + Vector3.up * 3f, face); }
                        }
                    }
                    else if (m.Type == Dragon)
                    {
                        speed = 2.8f;
                        if (ready && d < 5.5f) { m.Next = now + 2.8f; m.State = 1; m.Until = now + 1.5f; Attack(m, 12, me, you); }        // its tail
                        else if (ready)
                        {
                            m.Turn = m.Turn % 3 + 1;
                            if (m.Turn == 1) { m.Next = now + 4f; m.State = 1; m.Until = now + 2.2f; Attack(m, 10, me, me + way * 17f); }       // fire breath
                            else if (m.Turn == 2) { m.Next = now + 3.8f; m.State = 1; m.Until = now + 1.8f; Attack(m, 11, me, you); }            // fire falls down
                            else
                            {
                                float far = Mathf.Min(d, 14f);
                                m.Next = now + 4f; m.State = 2; m.Run = far / 1.4f; m.Until = now + 1.4f; m.Gx = wx; m.Gz = wz;
                                Attack(m, 13, me, me + way * far);
                            }
                        }
                    }
                    else                                 // the Slime King
                    {
                        speed = 2.2f;
                        if (ready)
                        {
                            float far = Mathf.Min(d, 12f);
                            m.Next = now + 3.4f; m.State = 2; m.Run = far / 1.1f; m.Until = now + 1.1f; m.Gx = wx; m.Gz = wz;
                            Attack(m, 8, me, me + way * far);
                        }
                    }
                }
                if (m.Type != Zombie && m.Type != Goblin && m.State != 2) speed *= quick;
                speed *= hard == 0 ? 0.88f : hard == 2 ? 1.12f : 1f;
                if (now < m.Slow) speed *= 0.5f;
                float oldX = m.X, oldZ = m.Z;
                m.X += wx * speed * dt;
                m.Z += wz * speed * dt;
                float own = WideOf[m.Type] + 0.25f;
                foreach (var o in obs)                   // around the pillars: x, z and how wide
                {
                    float ox = m.X - o.x, oz = m.Z - o.y, od = Mathf.Sqrt(ox * ox + oz * oz), need = o.z + own;
                    if (od < need && od > 0.01f) { m.X += ox / od * (need - od) + oz / od * 0.6f * dt * speed; m.Z += oz / od * (need - od) - ox / od * 0.6f * dt * speed; }
                }
                for (int k = 0; k < mons.Count; k++)     // not through each other
                {
                    if (k == i) continue;
                    float ox = m.X - mons[k].X, oz = m.Z - mons[k].Z, od = Mathf.Sqrt(ox * ox + oz * oz), need = own + WideOf[mons[k].Type];
                    if (od < need && od > 0.01f) { m.X += ox / od * (need - od) * 0.5f; m.Z += oz / od * (need - od) * 0.5f; }
                }
                if (how == 1 && Part(m.X, m.Z) != Part(oldX, oldZ))        // only through a door that is open
                {
                    bool fits = false;
                    for (int k = 0; k < 3; k++) fits |= (Gym.BuiltRoom >> k & 1) == 1 && Mathf.Abs(m.X - Doors[k].x) < (k == 2 ? 1.5f : 1.7f) && Mathf.Abs(m.Z - Doors[k].y) < (k == 2 ? 1.7f : 1.5f);
                    if (!fits) { m.X = oldX; m.Z = oldZ; }
                }
                m.X = Mathf.Clamp(m.X, -22.8f, 22.8f);
                m.Z = Mathf.Clamp(m.Z, -22.8f, 22.8f);
            }
            if (now > nextSend) Send(false);
            return true;
        }

        private static int Part(float x, float z) => z < -6f ? 0 : x < 0f ? 1 : 2;

        /// <summary>Zombies: to someone in another part of the graveyard through the doors, not through the walls.</summary>
        private static void Route(Mon m, Vector3 to, ref float wx, ref float wz, ref float d)
        {
            int here = Part(m.X, m.Z), there = Part(to.x, to.z);
            if (here == there) return;
            int door = here + there - 1;                 // 0-1 is door 0, 0-2 door 1, 1-2 door 2
            if ((Gym.BuiltRoom >> door & 1) == 0) door = here == 0 ? there == 1 ? 1 : 0 : there == 0 ? 2 : here == 1 ? 0 : 1;       // the other way round
            float gx = Doors[door].x, gz = Doors[door].y, side = door == 2 ? here == 1 ? 1f : -1f : here == 0 ? 1f : -1f;
            if (door == 2) gx += Mathf.Abs(m.Z - gz) < 1f ? side * 1.5f : -side * 1.2f; else gz += Mathf.Abs(m.X - gx) < 1f ? side * 1.5f : -side * 1.2f;
            float x = gx - m.X, z = gz - m.Z, far = Mathf.Max(Mathf.Sqrt(x * x + z * z), 0.01f);
            wx = x / far;
            wz = z / far;
            d = far + 25f;
        }

        /// <summary>Someone bought this door.</summary>
        internal static void OpenDoor(int i, int who)
        {
            if (!Games.Host) { Link.SendOwn("dundoor", i); return; }
            if (i < 0 || i > 2 || Mode != 1 || (Gym.BuiltRoom >> i & 1) == 1) return;
            Gym.PutRoom(Gym.NextRoom | 1 << i);
            Link.Announce($"{Games.Name(who)} opened a door!");
        }

        private static float Far(Vector3 p, Mon m) => (p.x - m.X) * (p.x - m.X) + (p.z - m.Z) * (p.z - m.Z);

        // ---- everyone ----

        /// <summary>Something in the dungeon got me. hurt = how much health. from = where it came from, for the shield.</summary>
        internal static void HitMe(int hurt, Vector3 from)
        {
            float now = Time.time;
            if (now < mySafe || !Fight || seenPhase != 0) return;
            if (Arms.Block(from)) { mySafe = now + 0.5f; return; }
            hurt += Waves.Hurts(Mode, seenRoom, seenHard);
            myHealth -= hurt;
            mySafe = now + 1.2f;
            Sfx.Me("ko", 0.7f);
            if (myHealth > 0) { Plugin.Show($"Hit! {myHealth} of {MostHealth} health left"); return; }
            myHealth = MostHealth;
            mySafe = now + 3f;
            Plugin.Show("You are down! Back to the door");
            Admin.Place(Gym.Place + Gym.Spot(0, UnityEngine.Random.Range(0, 10)), true);
            if (Games.Host) LoseHeart(Me); else Link.SendOwn("dunhurt");
        }

        internal static void Heal(int much)
        {
            if (!Fight || myHealth >= MostHealth) return;
            myHealth = Mathf.Min(MostHealth, myHealth + much);
            Sfx.Me("flagwin", 0.4f);
            Plugin.Show($"Healed! {myHealth} of {MostHealth} health");
        }

        private static void Cleared(int n, bool boss)
        {
            if (!Gym.Inside) return;
            Sfx.Me("flagwin", 0.7f);
            myHealth = MostHealth;
            if (Mode == 0) { Progress.DungeonRoom(n, boss, Hard); return; }
            Progress.Wave(Mode, n, boss, Hard, Mode == 2 && n >= LastWave);
            if (Mode != 1) return;
            Cash += 100;
            Plugin.Show($"Wave {n} is over! You have {Cash:N0} points for doors and things");
        }

        /// <summary>What a monster does now: everyone sees it and can still get out of the way.</summary>
        private static void Show(int id, int kind, Vector3 from, Vector3 to)
        {
            float now = Time.time;
            Vector3 a = Gym.Place + from, b = Gym.Place + to;
            var v = Views.Find(x => x.Id == id);
            if (v != null) { if (v.Dead > 0f) return; v.Strike = now; v.Kind = kind; }
            Beasts.Owner = id;
            if (kind == 0) Beasts.Hazard(Beasts.Zone, null, b, b, now, now + 0.55f, now + 0.72f, 1.25f, 2.4f, Vector3.one, "bmark", 2);
            else if (kind == 1)
            {
                Beasts.Hazard(Beasts.Shot, "bbone", a, b, now + 0.35f, now + 0.35f + Vector3.Distance(a, b) / 13f, 0f, 0.8f, 0.3f, Vector3.one * 1.3f, null, 2);
                Sfx.Play("throw", a, 0.7f, 6f, 1.5f);
            }
            else if (kind == 2) { Beasts.Hazard(Beasts.Zone, null, b, b, now, now + 1f, now + 1.25f, 4.6f, 3f, Vector3.one, "bmark", 3); Sfx.Play("growl", a, 1f, 14f, 1.6f); }
            else if (kind == 3)
            {
                float takes = Vector3.Distance(a, b) / 56f;
                for (int i = 1; i <= 4; i++) { var p = Vector3.Lerp(a, b, i / 4f); Beasts.Hazard(Beasts.Zone, null, p, p, now, now + 0.3f + i * takes, now + 0.5f + i * takes, 2.4f, 4f, Vector3.one, "bmark", 2); }
                Sfx.Play("roar", a, 1f, 14f, 1.8f);
            }
            else if (kind == 4) { Beasts.Hazard(Beasts.Zone, null, a, a, now, now + 0.95f, now + 1.2f, 5.2f, 4.5f, Vector3.one, "bmark", 3); Sfx.Play("growl", a, 1f, 14f, 0.9f); }
            else if (kind == 5)
            {
                Vector3 side = Vector3.Cross(b - a, Vector3.up).normalized;
                for (int i = -2; i <= 2; i++)
                {
                    var p = b + side * (i * 2.2f);
                    float wait = 0.4f + (i + 2) * 0.08f;
                    Beasts.Hazard(Beasts.Shot, "bbone", a, p, now + wait, now + wait + Vector3.Distance(a, p) / 14f, 0f, 0.9f, 0.3f, Vector3.one * 2f, null, 2);
                }
                Sfx.Play("throw", a, 1f, 10f, 0.8f);
            }
            else if (kind == 6) { Beasts.Hazard(Beasts.Zone, null, b, b, now, now + 0.75f, now + 0.9f, 1.3f, 1.8f, Vector3.one, "gmark", 2); Sfx.Play("splat", a, 0.6f, 5f, 1.4f); }
            else if (kind == 7) { Beasts.Hazard(Beasts.Zone, "spellblast", b, b, now, now + 1.25f, now + 1.6f, 2f, 3.4f, new Vector3(1.6f, 1f, 1.6f), "spellmark", 2); Sfx.Play("charge", a, 0.7f, 8f, 1.6f); }
            else if (kind == 8) { Beasts.Hazard(Beasts.Zone, null, b, b, now, now + 1.1f, now + 1.3f, 4.4f, 3f, Vector3.one, "gmark", 3); Sfx.Play("launch", a, 1f, 14f, 0.7f); }
            else if (kind == 9)
            {
                for (int i = 0; i < 6; i++) Beasts.AddBit("spellmark", (i % 2 == 1 ? a : b) + Vector3.up * (0.3f + i * 0.25f), Vector3.up * 0.6f, 0.7f, 0.9f, 0.2f, false);
                Sfx.Play("throw", b, 0.8f, 8f, 0.6f);
            }
            else if (kind == 10)                         // the dragon breathes fire: a line of flames, one after the other
            {
                for (int i = 1; i <= 7; i++) { var p = Vector3.Lerp(a, b, i / 7f); Beasts.Hazard(Beasts.Zone, "fireblast", p, p, now, now + 0.8f + i * 0.07f, now + 1.9f, 1.7f, 3f, new Vector3(1.7f, 1.5f, 1.7f), "bmark", 2); }
                Sfx.Play("roar", a, 1f, 18f, 1.3f);
            }
            else if (kind == 11)                         // fire falls on you and around you
            {
                for (int i = 0; i < 6; i++)
                {
                    float w = i * 1.257f, f = i > 0 ? 4.6f : 0f;
                    var p = b + new Vector3(Mathf.Sin(w) * f, 0f, Mathf.Cos(w) * f);
                    Beasts.Hazard(Beasts.Shot, "fireball", p + Vector3.up * 10f, p, now + 0.7f + i * 0.12f, now + 1.3f + i * 0.12f, 0f, 1.9f, 0f, Vector3.one * 3f, "bmark", 2);
                }
                Sfx.Play("roar", a, 1f, 18f, 1.7f);
            }
            else if (kind == 12) { Beasts.Hazard(Beasts.Zone, null, a, a, now, now + 0.9f, now + 1.15f, 6.4f, 2.6f, Vector3.one, "bmark", 3); Sfx.Play("growl", a, 1f, 18f, 0.8f); }
            else if (kind == 13) { Beasts.Hazard(Beasts.Zone, "fireblast", b, b, now, now + 1.4f, now + 1.7f, 5f, 4f, new Vector3(3f, 1f, 3f), "bmark", 3); Sfx.Play("launch", a, 1f, 18f, 0.6f); }
            else if (kind == 14)
            {
                Vector3 g = Gym.Place + GemAt;
                Sfx.Play("break", g, 0.8f, 14f, 1.5f);
                for (int i = 0; i < 6; i++) Beasts.AddBit("iceshard", g + UnityEngine.Random.insideUnitSphere * 0.6f, UnityEngine.Random.insideUnitSphere * 4f + Vector3.up * 3f, 1f, 0.6f, 0.02f, true);
            }
            Beasts.Owner = 0;
        }

        // ---- hitting them ----

        /// <summary>I hit this one. It counts right away for what I see; the host hears it a moment later.</summary>
        internal static void Cut(View v, int amount, int effect)
        {
            if (v == null || !v.Stands || amount < 1) return;
            amount = Arms.Boost(amount);
            Vector3 c = v.Feet + Vector3.up * (v.Tall * 0.6f);
            v.Flash = v.Told = Time.time;
            if (Mode == 1) Cash += v.Left > 0 && amount >= v.Left ? 60 : 10;
            v.Left = amount >= v.Left ? 0 : v.Left - amount;
            if (!IsBoss(v.Type)) Beasts.Stop(v.Id); else Plugin.Show($"{NameOf[v.Type]} hit! {amount}");
            if (!Games.Host && v.Left <= 0) { v.Dead = Time.time; Bits(v, c); if (v.Go != null) v.Go.SetActive(false); }
            Sfx.Play("tink", c, 0.9f, 4f, UnityEngine.Random.Range(0.9f, 1.2f));
            Beasts.AddBit("bspark", c, UnityEngine.Random.insideUnitSphere + Vector3.up * 2f, 0.5f, 0.25f, 0.02f, true);
            if (pending.TryGetValue(v.Id, out var had)) { had[0] = (int)Math.Min(100000000L, (long)had[0] + amount); had[1] |= effect; }
            else pending[v.Id] = new[] { Mathf.Min(amount, 100000000), effect };
        }

        private static void Flush()
        {
            if (pending.Count == 0 || Time.time < nextFlush) return;
            nextFlush = Time.time + 0.12f;
            var all = new List<KeyValuePair<int, int[]>>(pending);
            pending.Clear();
            if (all.Count > Most) all.RemoveRange(Most, all.Count - Most);
            if (Games.Host) { foreach (var kv in all) Damage(kv.Key, kv.Value[0], kv.Value[1]); return; }
            Link.SendOwn("dunhit", all.ConvertAll(x => x.Key).ToArray(), all.ConvertAll(x => x.Value[0]).ToArray(), all.ConvertAll(x => x.Value[1]).ToArray());
        }

        /// <summary>The place on this monster that is closest to p.</summary>
        internal static Vector3 Near(View v, Vector3 p) { var f = v.Feet; f.y += Mathf.Clamp(p.y - f.y, 0f, v.Tall); return f; }

        /// <summary>Something wide that I threw: everything it touches is hit once in a while.</summary>
        // ---- the pots: twelve in every room of the dungeon, in other places each time. Anything of yours smashes them; in one of four is a heart ----
        private const int Pots = 12;
        private static readonly float[,] PotSpots = { { -21.5f, -21.5f }, { 21.5f, -21.5f }, { -21.5f, 21.5f }, { 21.5f, 21.5f }, { -20f, -22.3f }, { 20f, -22.3f }, { -22.3f, -19.6f }, { 22.3f, -19.6f }, { -22.3f, -15.5f }, { 22.3f, -15.5f },
            { -22.3f, 0f }, { 22.3f, 0f }, { -22.3f, 13f }, { 22.3f, 13f }, { -6f, -22.3f }, { 6f, -22.3f }, { -15f, -22.3f }, { 15f, -22.3f }, { -18f, 22.3f }, { 18f, 22.3f }, { -6f, 22.3f }, { 6f, 22.3f } };
        private static readonly GameObject[] potGo = new GameObject[Pots];
        private static int potsRoom = -1, potsLeft;          // potsLeft: one bit for each pot that still stands

        private static Vector3 PotAt(int n, int i, out float size)
        {
            uint r = unchecked((uint)n * 2654435761u + 977u);
            int k = (int)(((r >> 7) % 22 + (uint)i * 7) % 22);
            size = 1f + (r >> (i % 9 + 3)) % 5 * 0.14f;
            return World(PotSpots[k, 0], 0f, PotSpots[k, 1]);
        }

        private static void PotsGone()
        {
            for (int i = 0; i < Pots; i++) { if (potGo[i] != null) Object.Destroy(potGo[i]); potGo[i] = null; }
            potsRoom = -1; potsLeft = 0;
        }

        private static void PotBreak(int i, bool mine)
        {
            if ((potsLeft >> i & 1) == 0) return;
            Vector3 p = PotAt(potsRoom, i, out float size);
            potsLeft &= ~(1 << i);
            if (potGo[i] != null) Object.Destroy(potGo[i]);
            potGo[i] = null;
            Sfx.Play("potbreak", p, 1f, 5f, UnityEngine.Random.Range(0.85f, 1.2f));
            for (int k = 0; k < 7; k++) Beasts.AddBit("potshard", p + Vector3.up * (0.4f * size), UnityEngine.Random.insideUnitSphere * 3.5f + Vector3.up * 2.5f, 1.3f, 0.32f * size, 0.02f, true);
            Beasts.AddBit("bdust", p + Vector3.up * 0.3f, new Vector3(0f, 0.6f, 0f), 0.7f, 0.5f, 1.2f, false);
            if (!mine) return;
            Link.SendOwn("dunpot", potsRoom, i);
            if ((potsRoom * 31 + i * 17) % 4 != 0) return;
            if (myHealth < MostHealth) { Heal(1); Plugin.Show("There was a heart in the pot!"); }
            else Plugin.Show("There was a heart in the pot, but your health is full");
        }

        private static void PotsTick()
        {
            int want = Mode == 0 && Gym.Kind == "dungeon" && seenPhase != 2 && seenPhase != 3 && seenRoom > 0 ? seenRoom : -1;
            if (want != potsRoom) { PotsGone(); potsRoom = want; potsLeft = want > 0 ? (1 << Pots) - 1 : 0; }
            if (potsRoom <= 0) return;
            for (int i = 0; i < Pots; i++)
            {
                if ((potsLeft >> i & 1) == 0 || potGo[i] != null) continue;
                Vector3 p = PotAt(potsRoom, i, out float size);
                var go = Beasts.Thing("pot");
                if (go == null) return;                  // not ready yet
                potGo[i] = go;
                go.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, i * 67 % 360, 0f));
                go.transform.localScale = Vector3.one * (1.3f * size);
            }
        }

        /// <summary>Something of mine went from a to b: the pots in its way are smashed.</summary>
        internal static void PotsHit(Vector3 a, Vector3 b, float reach)
        {
            if (potsRoom <= 0 || potsLeft == 0) return;
            for (int i = 0; i < Pots; i++)
            {
                if ((potsLeft >> i & 1) == 0) continue;
                Vector3 c = PotAt(potsRoom, i, out float size) + Vector3.up * (0.45f * size), ab = b - a;
                float l2 = ab.sqrMagnitude, k = l2 > 1e-6f ? Mathf.Clamp01(Vector3.Dot(c - a, ab) / l2) : 0f;
                if (Vector3.Distance(c, a + ab * k) < reach + 0.45f * size) PotBreak(i, true);
            }
        }

        internal static void Thrown(Vector3 at, float reach, int amount, int effect)
        {
            if (!Here) return;
            PotsHit(at, at, reach);
            foreach (var v in Views.ToArray())
            {
                if (!v.Stands || Time.time < v.ThrownAt || Vector3.Distance(at, Near(v, at)) > reach + v.Wide) continue;
                v.ThrownAt = Time.time + 0.45f;
                Cut(v, amount, effect);
            }
        }

        /// <summary>Does this bit of a way go through a monster?</summary>
        internal static bool Touches(Vector3 from, Vector3 to, out Vector3 at)
        {
            at = to;
            if (!Here) return false;
            int steps = Mathf.Clamp(Mathf.CeilToInt((to - from).magnitude / 0.3f), 1, 20);
            for (int i = 1; i <= steps; i++)
            {
                var q = Vector3.Lerp(from, to, i / (float)steps);
                foreach (var v in Views) if (v.Stands && Vector3.Distance(q, Near(v, q)) < v.Wide + 0.25f) { at = q; return true; }
            }
            return false;
        }

        /// <summary>The monster closest to where I point.</summary>
        internal static bool Aim(Vector3 start, Vector3 dir, float far, out Vector3 found)
        {
            float least = 0.8f;
            bool any = false;
            found = Vector3.zero;
            foreach (var v in Views)
            {
                if (!v.Stands) continue;
                Vector3 p = v.Feet + Vector3.up * (v.Tall * 0.6f), way = p - start;
                if (way.magnitude > far || Vector3.Dot(way.normalized, dir) < least) continue;
                least = Vector3.Dot(way.normalized, dir);
                found = p;
                any = true;
            }
            return any;
        }

        private static void Bits(View v, Vector3 p)
        {
            bool bones = v.Type == Skeleton || v.Type == Knight, big = IsBoss(v.Type);
            for (int k = 0; k < (big ? 10 : 4); k++)
                Beasts.AddBit(bones ? "bbone" : "bgoo", p, UnityEngine.Random.insideUnitSphere * 5f + Vector3.up * 3f, 1.2f, big ? 1.2f : 0.5f, 0.02f, true);
        }

        private static void Turn(View v, char g, float x)
        {
            if (v.Part.TryGetValue(g, out var tr) && tr != null) tr.localRotation = Quaternion.Euler(x, 0f, 0f);
        }

        private static void Twist(View v, char g, float x, float y, float z) { if (v.Part.TryGetValue(g, out var tr) && tr != null) tr.localRotation = Quaternion.Euler(x, y, z); }

        /// <summary>The dragon: its wings beat, its tail sweeps, and its neck goes back before the fire.</summary>
        private static void Wings(View v, Vector3 p, float now, float since)
        {
            bool flies = v.Kind == 13 && since < 1.4f, breath = (v.Kind == 10 || v.Kind == 11) && since < 2f;
            float beat = flies ? 42f * Mathf.Sin(now * 16f) : 9f * Mathf.Sin(now * 2.2f) + 6f;
            float neck = breath ? since < 0.7f ? -28f * Mathf.SmoothStep(0f, 1f, since / 0.7f) : -28f + 46f * Mathf.SmoothStep(0f, 1f, (since - 0.7f) / 0.2f) : 4f * Mathf.Sin(now * 1.7f);
            Twist(v, 'l', 0f, 0f, -beat);
            Twist(v, 'r', 0f, 0f, beat);
            Twist(v, 'h', neck, breath ? 0f : 10f * Mathf.Sin(now * 0.9f), 0f);
            Twist(v, 't', 0f, v.Kind == 12 && since < 1.2f ? 360f * Mathf.SmoothStep(0f, 1f, (since - 0.7f) / 0.45f) : 16f * Mathf.Sin(now * 1.4f), 0f);
            var ahead = Quaternion.Euler(0f, v.Syaw, 0f) * Vector3.forward;
            if (breath && since > 0.7f && UnityEngine.Random.value < 25f * Time.deltaTime) Beasts.AddBit("fireball", p + Vector3.up * 4.6f + ahead * 4f, ahead * 13f + Vector3.down * 4.5f + UnityEngine.Random.insideUnitSphere, 0.7f, 1f, 2f, false);
        }

        internal static void Tick()
        {
            float now = Time.time, dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (!Games.Host && on) { on = false; mons.Clear(); }
            if (!Here)
            {
                if (Views.Count > 0) { foreach (var v in Views) Gone(v); Views.Clear(); }
                seenPhase = 2;
                myHealth = 0;
                if (potsRoom != -1) PotsGone();
                Arms.Away();
                return;
            }
            if (!Games.Host && now - heard > 8f && Views.Count > 0) { foreach (var v in Views) Gone(v); Views.Clear(); }
            if (myHealth <= 0) myHealth = MostHealth;
            PotsTick();
            Flush();
            if (Mode == 0) Rooms.Tick(dt, seenPhase);
            float pace = Arms.Class == Arms.Healer ? 25f : Extra.Skill(Extra.Life) >= 4 ? 40f : 0f;
            if (pace > 0f && Fight)
            {
                if (myHealth >= MostHealth || now < nextRegen - 41f) nextRegen = now + pace;
                else if (now > nextRegen) { nextRegen = now + pace; Heal(1); }
            }
            for (int i = Views.Count - 1; i >= 0; i--)
            {
                var v = Views[i];
                Vector3 p = v.Feet;
                if (v.Dead > 0f && v.Hp > 0f)            // I saw it die, but the host still has it: back it comes
                {
                    if (now - v.Dead < 1.2f) continue;
                    v.Dead = 0f;
                    v.Left = (int)v.Hp;
                    if (v.Go != null) v.Go.SetActive(true);
                }
                bool big = IsBoss(v.Type);
                if (v.Hp <= 0f || now - v.Seen > 3f)     // it falls apart
                {
                    if (v.Hp <= 0f)
                    {
                        if (v.Dead <= 0f) Bits(v, p + Vector3.up * (v.Tall * 0.5f));
                        Sfx.Play("break", p, 0.8f, 6f, big ? 0.8f : 1.6f);
                    }
                    Gone(v);
                    Views.RemoveAt(i);
                    continue;
                }
                if (v.Go == null)
                {
                    v.Part.Clear();
                    v.Go = Beasts.Build(ModelOf[v.Type], v.Type == Dragon ? "bhlr12t" : "bhlr12", v.Part);
                    if (v.Go == null) continue;
                }
                bool stunned = (v.Flags & Stunned) != 0, slimy = v.Type == Slime || v.Type == Slimelet || v.Type == King;
                float beforeX = v.Sx, beforeZ = v.Sz, ease = 1f - Mathf.Exp(-12f * dt), size = SizeOf[v.Type];
                v.Sx += (v.X - v.Sx) * ease;
                v.Sz += (v.Z - v.Sz) * ease;
                v.Syaw += Mathf.DeltaAngle(v.Syaw, v.Yaw) * ease;
                float speed = Mathf.Sqrt((v.Sx - beforeX) * (v.Sx - beforeX) + (v.Sz - beforeZ) * (v.Sz - beforeZ)) / Mathf.Max(dt, 0.001f);
                float swing = Mathf.Sin(now * (big ? 7f : 12f)) * Mathf.Clamp01(speed / 2f) * 38f, since = now - v.Strike;
                float arm = since < 0.5f ? -130f * Mathf.SmoothStep(0f, 1f, since / 0.4f) : since < 0.8f ? -130f + 170f * Mathf.SmoothStep(0f, 1f, (since - 0.5f) / 0.12f) : 0f, up = Mathf.Abs(swing) * 0.002f;
                Vector3 scale = Vector3.one * size;
                if (slimy)                               // it hops and wobbles
                {
                    float jump = v.Kind == 6 ? 0.75f : 1.1f, hop = since < jump && (v.Kind == 6 || v.Kind == 8) ? Mathf.Sin(since / jump * Mathf.PI) : 0f, wob = Mathf.Sin(now * 6f + v.Id) * 0.06f;
                    up = hop * (v.Type == King ? 4f : 1.3f) + Mathf.Abs(Mathf.Sin(now * 5f + v.Id)) * 0.12f * Mathf.Clamp01(speed);
                    scale = new Vector3(size * (1f + wob - hop * 0.12f), size * (1f - wob + hop * 0.2f), size * (1f + wob - hop * 0.12f));
                }
                if (v.Type == Dragon && v.Kind == 13 && since < 1.4f) up = Mathf.Sin(since / 1.4f * Mathf.PI) * 3.5f;       // it flies
                if (now - v.Flash < 0.12f) scale *= 1.12f;       // it was hit
                p = World(v.Sx, up, v.Sz);
                v.Go.transform.localScale = scale;
                v.Go.transform.SetPositionAndRotation(p, stunned ? Quaternion.Euler(8f * Mathf.Sin(now * 9f), v.Syaw, 8f * Mathf.Cos(now * 9f)) : Quaternion.Euler(since < 0.8f && !slimy ? -6f : 0f, v.Syaw, 0f));
                Turn(v, '1', swing); Turn(v, '2', -swing);
                if (v.Type == Dragon) Wings(v, p, now, since);
                else if (v.Type == Zombie)               // its arms are always out
                {
                    float claw = since < 0.6f ? -50f * Mathf.Sin(since / 0.6f * Mathf.PI) : 0f, hang = 6f * Mathf.Sin(now * 3f + v.Id);
                    Turn(v, 'l', claw + hang);
                    Turn(v, 'r', claw - hang);
                }
                else { Turn(v, 'l', swing * 0.8f); Turn(v, 'r', since < 0.8f ? arm : -swing * 0.8f); }
                if ((v.Flags & Burning) != 0 && UnityEngine.Random.value < 14f * dt) Beasts.AddBit("burst", p + Vector3.up * UnityEngine.Random.Range(0.1f, v.Tall), Vector3.up * 1.6f, 0.45f, 0.3f * v.Wide + 0.1f, -0.1f, false);
                if ((v.Flags & Poisoned) != 0 && UnityEngine.Random.value < 8f * dt) Beasts.AddBit("bgoo", p + Vector3.up * UnityEngine.Random.Range(0.1f, v.Tall), Vector3.up * 0.8f, 0.6f, 0.14f, 0.02f, false);
                if (stunned && UnityEngine.Random.value < 6f * dt) Beasts.AddBit("bspark", p + Vector3.up * (v.Tall + 0.2f), UnityEngine.Random.insideUnitSphere, 0.5f, 0.2f, 0.02f, false);
                if ((v.Flags & Slowed) != 0 && UnityEngine.Random.value < 7f * dt) Beasts.AddBit("bfluff", p + Vector3.up * UnityEngine.Random.Range(0f, v.Tall), Vector3.down * 0.5f, 0.6f, 0.2f, 0.02f, false);
            }
            Arms.Tick(dt);
        }

        // ---- messages ----

        /// <summary>True if the message was one of these.</summary>
        internal static bool Message(PunPlayer from, string what, object[] d)
        {
            if (!what.StartsWith("dun", StringComparison.Ordinal)) return false;
            bool host = from.IsMasterClient;
            if (what == "dunshot" || what == "dunheal") Arms.Message(from, what, d);
            else if (what == "dun")
            {
                if (!host || Games.Host || d.Length < 6 || !(d[1] is int nowRoom) || !(d[2] is int nowHearts) || !(d[3] is int left) || !(d[4] is int nowPhase) || !(d[5] is float[] f) || f.Length % Each != 0 || f.Length > Most * Each) return true;
                if (nowPhase < 0 || nowPhase > 29) return true;
                int was = seenRoom, before = seenPhase;
                seenHard = nowPhase / 10;
                nowPhase %= 10;
                heard = Time.time;
                Heard(nowRoom, nowHearts, left, nowPhase, f);
                if (seenRoom == 1 && before == 2 && was != 1) { myHealth = 0; Cash = 0; Arms.NewGame(); }                                                // a new game: full health
                if (Mode == 0 && (seenRoom != was && was != 0 || seenPhase == 3 && before != 3) && Fight) Gym.GoTo(Gym.Spot(0, Me % 10));                      // a new room: back to the door
            }
            else if (what == "dunpot") { if (!from.IsLocal && d.Length > 2 && d[1] is int potRoom && d[2] is int pot && potRoom == potsRoom && pot >= 0 && pot < Pots) PotBreak(pot, false); }
            else if (what == "dunatk")
            {
                if (host && !Games.Host && Here && d.Length > 4 && d[1] is int id && id > 0 && d[2] is int kind && d[3] is Vector3 a && d[4] is Vector3 b && a.sqrMagnitude < 3600f && b.sqrMagnitude < 3600f) Show(id, kind, a, b);
            }
            else if (what == "dunstop") { if (host && !Games.Host && d.Length > 1 && d[1] is int gone && gone > 0) Beasts.Stop(gone); }
            else if (what == "dunhit")
            {
                if (!Games.Host || d.Length < 4 || !(d[1] is int[] ids) || !(d[2] is int[] amounts) || !(d[3] is int[] effects) || ids.Length > Most || amounts.Length != ids.Length || effects.Length != ids.Length || !Link.Ready(from, "dunhit", 0.05f)) return true;
                for (int i = 0; i < ids.Length; i++) Damage(ids[i], amounts[i], effects[i]);
            }
            else if (what == "dunhurt") { if (Games.Host && Link.Ready(from, "dunhurt", 2f)) LoseHeart(from.ActorNumber); }
            else if (what == "dunclear") { if (host && d.Length > 2 && d[1] is int n && d[2] is bool boss && n >= 1 && n <= (Mode != 0 ? 999 : Rooms.Last) && Link.Ready(from, "dunclear", 5f)) Cleared(n, boss); }
            else if (what == "dunchest") { if (host && !Games.Host && d.Length > 2 && d[1] is int kindOf && d[2] is Vector3 spot && spot.sqrMagnitude < 1600f && Link.Ready(from, "dunchest", 4f)) Rooms.Chest(kindOf, spot); }
            else if (what == "dunbuy") { if (Games.Host && d.Length > 1 && d[1] is int thing && Link.Ready(from, "dunbuy", 0.5f)) Hears(from.ActorNumber, thing); }
            else if (what == "dundoor" || what == "zdoor") { if (Games.Host && on && d.Length > 1 && d[1] is int door) OpenDoor(door, from.ActorNumber); }
            else if (what == "dunover") { if (host) { seenPhase = 2; seenRoom = 0; } }
            return true;
        }
    }
}
