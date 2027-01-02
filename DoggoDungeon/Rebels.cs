// The commander of Foxwood Camp: the bell rings, her soldiers come out of their houses, and Captain Rusk comes out on the balcony of the office. She speaks to them on the
// parade ground, stops, points at a player, and all of them run at the players.
// What they look like is in art/rebels.txt, the same file as in the Quest version. Quest and PC players are in the same fight, so the numbers, the messages
// and what they mean are the same as in rebels.c of the Quest version: change them only in both.
// The host moves everyone and counts. Every player's own game says whether that player was hit, and what that player's blades and bullets hit.
// While the fight lasts the flare gun is a pistol. Every soldier has a health bar and falls after two or three hits, or one strong one; Rusk only takes damage while she staggers.
using System;
using System.Collections.Generic;
using AoQShared;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;
using Object = UnityEngine.Object;
using PunPlayer = Photon.Realtime.Player;
using Raw = OVRInput.RawButton;

namespace DoggoLeveling
{
    internal static class Rebels
    {
        internal const string Name = "Captain Rusk", Stat = "rusk";
        private const int Stand = 0, Run = 1, Up = 2, Strike = 3, Circle = 4, Speak = 5, Point = 6, Stagger = 7, Aim = 8, Shoot = 9, Lunge = 10, Fall = 11;
        private const int Walk = 12, Leap = 13, Land = 14;      // only while they gather: everyone works that out from the clock, it is never sent
        private const int Off = 0, Speech = 1, Soldiers = 2, Boss = 3, Over = 4;

        // ---- the numbers, the same as in rebels.c ----
        private const int First = 24, More = 8, Most = 48, Called = 6, Ids = Most + 2 * Called + 1, Looks = 6, AtOnce = 4, Mag = 8, Each = 6, PerMessage = 24;
        private const float Gather = 22f, Late = 2.2f, Gap = 0.7f, There_ = 20.6f, Slow = 2.2f, RunsFrom = 3.6f;      // they have so long to come; the first one leaves, then one after the other; when they stand; metres a second
        private const float SoldierHealth = 1000f, MyBulletHurts = 500f, Flinch = 0.45f;
        private const float SpeechEnds = 13.8f, Near = 1.9f, StrikeReach = 2.1f, Step = 1.6f, StrikeTime = 0.45f;
        private const float LungeWait = 0.65f, LungeTime = 0.45f, LungeFar = 8f, LungeFrom = 9f, LungeWide = 1.1f, LungeSay = 0.35f, Missed = 2.8f, Open = 5f, BucklesBack = 1f;
        private const float AimTime = 1.2f, Fixed = 0.35f, ShootTime = 0.3f, Between = 0.5f, HerBullet = 70f;
        private const float Health = 9000f, BulletBoss = 450f, MyBullet = 90f, BulletFar = 120f, BulletWide = 0.12f, BodyWide = 0.32f, BuckleWide = 0.17f, ReloadTime = 2f, ShotEvery = 0.28f;

        private static readonly float[] SayAt = { 0.6f, 3f, 5.6f, 8.4f, 10.8f, 12.4f };
        private static readonly string[] Says =
        {
            "Backs straight! Chins up!", "Somebody has been sleeping in the hay again.", "And somebody ate my plum cake. The WHOLE cake.", "I asked nicely. Nobody said a word.", "...",
            "YOU! Crumbs on your collar! GET THEM!"
        };

        /// <summary>A soldier, or Rusk herself: number 0.</summary>
        private sealed class One
        {
            internal int Id, Act, Target = -1;
            internal bool There, Dead, Judged, Attacker, Sound;
            internal float X, Z, Yaw, ActAt, Sx, Sz, Sh, Syaw, Legs, Rest, KeepUntil, DeadAt, Seen, Pace;      // X Z = what the host says, S = what I see
            internal float Left, Pale, HitAt, High, Cut0, Cut1, Struck;      // the part of the health that is left, and the pale piece of the bar that follows it
            internal bool Waits;                         // still in the house
            internal float FromX, FromZ;                 // where she stood when her lunge began
            internal float TellX, TellZ, TellYaw, TellAt; internal int TellAct = -1;       // what the others heard last
            internal Vector3 Way;                        // the way it falls
            internal GameObject Go;
            internal readonly Dictionary<char, Transform> Part = new Dictionary<char, Transform>();
            internal readonly Vector3[] Turn = new Vector3[Joints.Length];
            internal float Lift;
            internal Vector3 Feet => new Vector3(Sx, Sh, Sz);
        }

        private static readonly One[] all = new One[Ids];
        private static Pet[] models = new Pet[0];
        private static int phase, layout, seed, count, crowd = 1, top, calls, buckles, shown, shotsLeft, times, victim = -1;
        private static float began, phaseAt, heard, nextSend, lastSend, nextStart, nextThink, health, most, part01, quiet, wait, standsAt, staggerFor, bucklesAt, lungeAt;
        private static bool tellSoon, gotSomeone, fixedAim, placeMe;
        private static One Rusk => all[0];

        internal static bool Here => phase > Off && phase < Over || wait > 0f;
        internal static Vector3 At => phase == Boss ? new Vector3(Rusk.Sx, 0f, Rusk.Sz) : Spot(0f, 4f);
        private static bool Map => Plugin.Map.Contains("Training");
        private static bool Fight => phase == Soldiers || phase == Boss;
        private static int Me => PhotonNetwork.InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : 1;

        // ---- where: the platform of the camp. +z = towards the soldiers ----

        private static Vector3 Middle => (layout > 0 ? layout : Forest.Camp.Wanted()) == 1 ? new Vector3(-186f, 0f, 62f) : new Vector3(-160f, 0f, 58f);
        private static Vector3 Spot(float x, float z) => Middle + new Vector3(x, 0f, z);
        private static float Floor(float x, float z) { var m = Middle; return Mathf.Abs(x - m.x) < 4.2f && Mathf.Abs(z - m.z) < 2.6f ? 0.72f : 0f; }

        internal static void Init(Harmony h)
        {
            models = Pets.Read(Pics.Lines("rebels.txt"));
            for (int i = 0; i < Ids; i++) all[i] = new One { Id = i };
            // As long as it is a pistol the game's own flare gun does nothing.
            foreach (var t in new[] { typeof(NetworkFlareGun), Safe.Type("FireFlare") })
                Safe.Patch(h, Safe.Method(t, "Update"), prefix: Safe.Hook(typeof(Rebels), nameof(BeforeFlare)));
            fGun = Safe.Field(typeof(NetworkFlareGun), "flareGun");
            fMouth = Safe.Field(typeof(NetworkFlareGun), "barrelEnd");
        }

        private static Pet Model(string id) { foreach (var m in models) if (m.Id == id) return m; return null; }
        private static GameObject Thing(string id) { var m = Model(id); return m != null ? Frost.Thing(m) : null; }

        internal static void Clear()                     // a new level: the objects are gone
        {
            phase = Off; wait = 0f; layout = 0; victim = -1; placeMe = false;
            foreach (var o in all) if (o != null) { o.There = o.Dead = false; o.Go = null; o.Part.Clear(); }
            bar = line = lane = pistol = null; barFill = null; sign = null; gun = null;
            shots.Clear(); flashes.Clear(); hidden.Clear(); others.Clear(); bars = null;
        }

        private static void Remove()
        {
            foreach (var o in all) { Gone(o); o.There = o.Dead = false; }
            foreach (var s in shots) Away(s.Go);
            foreach (var s in flashes) Away(s.Key);
            Away(bar); Away(line); Away(lane); Away(bars);
            if (sign != null) Object.Destroy(sign.gameObject);
            PistolAway();
            shots.Clear(); flashes.Clear();
            bar = line = lane = bars = null; barFill = null; sign = null;
            phase = Off; wait = 0f; layout = 0; victim = -1; placeMe = false;
            quiet = Time.time + 2f;                      // late messages must not bring them back
        }

        private static void Away(GameObject g) { if (g != null) Object.Destroy(g); }
        private static void Gone(One o) { Away(o.Go); o.Go = null; o.Part.Clear(); }

        // ---- the menu ----

        private static int Alive { get { int n = 0; for (int i = 1; i < Ids; i++) if (all[i] != null && all[i].There && !all[i].Dead) n++; return n; } }

        internal static string Status()
        {
            if (wait > 0f) return "The camp is being built. Captain Rusk comes right after it.";
            if (Gathering) return "The bell rings! Captain Rusk and her soldiers come to the parade ground.";
            if (phase == Speech) return "Captain Rusk speaks to her soldiers.";
            if (phase == Soldiers) return $"Captain Rusk: {shown} soldiers left. Two or three hits for each. One hit and you are dead.";
            if (phase == Boss) return $"Captain Rusk: {Mathf.CeilToInt(100f * part01)}% health left. " + (Rusk.Act == Stagger ? "She staggers: hit her now!" : "Dodge her lunge, or shoot off her buckles.");
            return "She is not here.";
        }

        internal static void Summon()
        {
            var pm = PlayerManager.instance;
            if (!Map) { Plugin.Say("Captain Rusk is on the Training map. Go there first", true); return; }
            if (pm == null || pm.player == null || Gym.Inside || !PhotonNetwork.InRoom || Time.time < quiet || Model("rusk") == null) { Plugin.Say("Not now. Go to the normal map and try again", true); return; }
            if (!Forest.Camp.Up)
            {
                if (Forest.Camp.Wanted() == 0) Forest.Camp.Choose(1);       // the small one
                wait = Time.time + 25f;
                standsAt = 0f;
                Plugin.Say("First the camp is built. She comes right after it");
                return;
            }
            Start();
        }

        internal static void Dismiss()
        {
            if (!Games.Host || !Here) return;
            if (phase > Off) Link.SendOwn("rebel", 5, 0, Mathf.RoundToInt(Time.time - began));
            Remove();
        }

        internal static void Weaken(int percent)
        {
            if (!Games.Host || !Fight) { Plugin.Say("There is nobody to weaken yet", true); return; }
            int left = Alive * (100 - Mathf.Clamp(percent, 0, 99)) / 100;
            if (phase == Soldiers) for (int i = Ids - 1; i > 0 && Alive > left; i--) Kill(all[i], Vector3.forward);
            else { health = Mathf.Max(1f, health * (100 - Mathf.Clamp(percent, 0, 99)) / 100f); part01 = health / most; tellSoon = true; }
            Plugin.Say($"Captain Rusk and her soldiers: {percent}% weaker");
        }

        // ---- the start ----

        private static int Players(out int place)
        {
            int n = 0;
            place = 0;
            foreach (var p in PhotonNetwork.PlayerList) if (Frost.Sees(p)) { if (p.IsLocal) place = n; n++; }
            return Mathf.Max(1, n);
        }

        private static void Start()
        {
            int players = Players(out _), size = Forest.Camp.Wanted() == 1 ? 1 : 2;
            Begin(size, UnityEngine.Random.Range(1, 1000000), players);
            nextStart = Time.time + 4f;
            Link.SendOwn("rebel", 0, layout, seed, players);
            Link.Announce("The bell rings! Everyone to the parade ground. Captain Rusk comes out on the balcony");
            PlaceMe();
        }

        private static void Begin(int size, int s, int players)
        {
            Remove();
            quiet = 0f;
            layout = size; seed = s;
            crowd = players;
            top = count = Mathf.Clamp(First + More * (players - 1), First, Most);
            phase = Speech;
            began = heard = campSeen = Time.time;
            phaseAt = began + Gather;                    // the speech is still to come: until then the clock of this part is below zero
            rung = -1;
            most = health = Health * Frost.Size(Frost.Commander);
            part01 = 1f; buckles = 7; bucklesAt = 0f; calls = times = shotsLeft = 0; shown = count; said = -1; ammo = Mag; reload = 0f; nextTip = 0f; died = false;
            Array.Clear(nextCut, 0, 2);
            var p = Spot(-1.5f, 1.6f);
            Put(Rusk, p.x, p.z, 0f, Speak);
            for (int k = 0; k < count; k++) { p = Spot(-8.75f + 3.5f * (k % 6), 9f + 3f * (k / 6)); Put(all[k + 1], p.x, p.z, 180f, Stand); }
        }

        /// <summary>In front of the platform, next to each other.</summary>
        private static void PlaceMe()
        {
            placeMe = false;
            if (Gym.Inside) return;
            int n = Players(out int i);
            Admin.Place(Spot((i - (n - 1) * 0.5f) * 1.4f, 5.6f), true);
        }

        private static void Put(One o, float x, float z, float yaw, int act)
        {
            Gone(o);
            o.There = true; o.Dead = o.Judged = o.Attacker = o.Sound = false;
            o.X = o.Sx = o.FromX = x; o.Z = o.Sz = o.FromZ = z; o.Yaw = o.Syaw = yaw; o.Sh = Floor(x, z);
            o.Act = act; o.TellAct = -1; o.ActAt = o.Seen = Time.time; o.Target = -1; o.Rest = o.KeepUntil = o.DeadAt = o.Pace = o.Lift = o.HitAt = o.High = o.Cut0 = o.Cut1 = o.Struck = 0f; o.Left = o.Pale = 1f; o.Waits = false;
            o.Legs = o.Id * 1.7f;
            Array.Clear(o.Turn, 0, o.Turn.Length);
        }

        // ---- how they come ----
        // The bell on the office rings. The soldiers come out of the doors of the other houses, one after the other, and walk to their places. Captain Rusk comes out on the balcony,
        // points at the yard, jumps over the rail and walks to the platform. All of it follows from the clock alone, so everyone sees the same, also who comes late.
        // The ways were tried against everything solid in both camps, and so that nobody walks through another one. The same as in rebels.c.

        private static bool Gathering => phase == Speech && Time.time < phaseAt;
        private static readonly float[] BellAt = { 0.3f, 2.7f, 5.1f, 7.5f };
        private static int rung;
        // from the middle of the platform: in the house, the door, outside, and past what stands in the way. The whole camp first, then the small one
        private static readonly float[,,] Doors =
        {
            { { -25.6f, 62f, -28f, 62f, -30.6f, 62f, -30.6f, 54.5f }, { 6f, 60.6f, 6f, 57.8f, 6f, 54.5f, 6f, 54.5f }, { 30.4f, 62f, 28f, 62f, 25.4f, 62f, 25.4f, 54.5f }, { -53.4f, -2f, -51f, -2f, -47f, -2f, -29f, 0f }, { 64f, -18.5f, 61.5f, -18.5f, 58.4f, -18.5f, 33f, 1f } },
            { { -23f, 52.6f, -23f, 49.8f, -23f, 46.5f, -23f, 46.5f }, { 13f, 52.6f, 13f, 49.8f, 13f, 46.5f, 13f, 46.5f }, { -42.4f, 4f, -40f, 4f, -35.2f, 4f, -35.2f, 4f }, { 46f, -12.5f, 43.5f, -12.5f, 40.2f, -12.5f, 30f, 1f }, { 46.8f, 26f, 45f, 26f, 41.5f, 26f, 41.5f, 26f } }
        };
        private static readonly string[] DoorOf = { "124444112331003133000222030122130012331232300112", "220433220430241144003111021144022144200114202014" };      // which door each of them comes out of
        private static readonly string[] TurnOf = { "aaabcdcdbdcbcaeebaebdcdeffggfgfgihhiihihjjkkjkjk", "daabcdebccbbcaabdedeadecfffgfgggihhihihijkjkkjkj" };      // and as which one, a = first
        private static readonly Vector2[] Upstairs = { new Vector2(0f, -36.5f), new Vector2(0f, -31f) }, ToPlatform = { new Vector2(0f, -27.7f), new Vector2(0f, -4.6f), new Vector2(0f, -2.4f), new Vector2(-1.5f, -0.6f), new Vector2(-1.5f, 1.6f) };
        private static readonly Vector2[] steps = new Vector2[5];
        private const float OutAt = 2f, OutTime = 3.3f, PointAt = 5.7f, PointTime = 1.6f, LeapAt = 7.9f, LeapTime = 1.58f, LandTime = 0.5f, UpTo = 21.2f, LeapUp = 5.6f, Balcony = 3.4f;

        /// <summary>So far along a way. Returns how long all of it is.</summary>
        private static float Along(Vector2[] way, float far, out Vector2 at, out float yaw)
        {
            float all = 0f;
            at = way[0]; yaw = 0f;
            for (int i = 1; i < way.Length; i++)
            {
                var d = way[i] - way[i - 1];
                float l = d.magnitude;
                if (l < 0.01f) continue;
                if (far >= all) { at = way[i - 1] + d * Mathf.Min(1f, (far - all) / l); yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg; }
                all += l;
            }
            return all;
        }

        /// <summary>Where this one is so many seconds after the bell began, and what it does there.</summary>
        private static void Comes(One o, float t)
        {
            Vector2 at;
            float yaw, high = 0f, since = t;
            int act = Stand;
            o.Waits = false;
            if (o.Id > 0)
            {
                int k = (o.Id - 1) % Most, c = layout == 1 ? 0 : 1, d = DoorOf[c][k] - '0';
                for (int i = 0; i < 4; i++) steps[i] = new Vector2(Doors[c, d, i * 2], Doors[c, d, i * 2 + 1]);
                steps[4] = new Vector2(-8.75f + 3.5f * (k % 6), 9f + 3f * (k / 6));
                float leaves = Late + Gap * (TurnOf[c][k] - 'a'), all = Along(steps, 0f, out _, out _), pace = Mathf.Max(Slow, all / (There_ - leaves)), far = (t - leaves) * pace;
                o.Waits = far < 0f;
                Along(steps, Mathf.Max(0f, far), out at, out yaw);
                if (far < (steps[1] - steps[0]).magnitude + 0.3f) high = 0.12f;            // the floor of the house
                if (far >= all) yaw = 180f; else act = pace > RunsFrom ? Run : Walk;
            }
            else if (t < LeapAt)
            {
                Along(Upstairs, (t - OutAt) / OutTime * 5.5f, out at, out yaw);
                yaw = 0f; high = Balcony;
                if (t > OutAt && t < OutAt + OutTime) act = Walk;
                else if (t > PointAt && t < PointAt + PointTime) { act = Point; since = t - PointAt; }
                else if (t > LeapAt - 0.3f) act = Land;                                    // down on her knees, and up
            }
            else if (t < LeapAt + LeapTime)                                               // over the rail, 1.1 metres high
            {
                since = t - LeapAt; act = Leap; yaw = 0f;
                at = Vector2.Lerp(Upstairs[1], ToPlatform[0], since / LeapTime);
                high = Mathf.Max(0f, Balcony + LeapUp * since - 4.9f * since * since);
            }
            else
            {
                float walks = LeapAt + LeapTime + LandTime, all = Along(ToPlatform, 0f, out _, out _);
                Along(ToPlatform, Mathf.Max(0f, t - walks) / (UpTo - walks) * all, out at, out yaw);
                act = t < walks ? Land : t < UpTo ? Walk : Stand;
                since = t < walks ? t - LeapAt - LeapTime : t - walks;
                high = 0.72f * Mathf.Clamp01((at.y + 4.6f) / 2f);
            }
            if (act != o.Act) { o.Act = act; o.Sound = o.Judged = false; }
            o.ActAt = Time.time - since;
            var m = Middle;
            o.X = o.FromX = m.x + at.x; o.Z = o.FromZ = m.z + at.y; o.Yaw = yaw; o.High = high;
            if (o.Waits) { o.Sx = o.X; o.Sz = o.Z; o.Syaw = yaw; o.Sh = high; }
        }

        /// <summary>All of them. Who would walk through another one goes past at his side: that also follows from the clock alone.</summary>
        private static void AllCome(float t)
        {
            foreach (var o in all) if (o.There && !o.Dead && (o.Id > 0 || t < Gather)) Comes(o, t);
            if (t > Gather) return;
            Array.Clear(shiftX, 0, Ids); Array.Clear(shiftZ, 0, Ids);
            for (int i = 1; i < Ids; i++)
                for (int k = i + 1; k < Ids; k++)
                {
                    One a = all[i], b = all[k];
                    if (!a.There || !b.There || a.Waits || b.Waits || a.Act == Stand && b.Act == Stand) continue;
                    float dx = a.X - b.X, dz = a.Z - b.Z;
                    if (dx * dx + dz * dz > 0.72f) continue;
                    var way = Ahead((a.Act == Stand ? b : a).Yaw);
                    float along = dx * way.x + dz * way.z, side = dx * way.z - dz * way.x, more = Mathf.Sqrt(Mathf.Max(0f, 0.72f - along * along)) - Mathf.Abs(side);
                    if (more <= 0f) continue;
                    if (side < 0f) more = -more;
                    float mine = a.Act == Stand ? 0f : b.Act == Stand ? 1f : 0.5f;
                    shiftX[i] += way.z * more * mine; shiftZ[i] -= way.x * more * mine;
                    shiftX[k] -= way.z * more * (1f - mine); shiftZ[k] += way.x * more * (1f - mine);
                }
            for (int i = 1; i < Ids; i++) { all[i].X += Mathf.Clamp(shiftX[i], -1f, 1f); all[i].Z += Mathf.Clamp(shiftZ[i], -1f, 1f); }
        }
        private static readonly float[] shiftX = new float[Ids], shiftZ = new float[Ids];

        /// <summary>The bell: everyone hears it by the same clock.</summary>
        private static void Bell(float t)
        {
            for (int i = 0; i < BellAt.Length; i++)
                if (i > rung && t >= BellAt[i]) { rung = i; if (t < BellAt[i] + 0.8f) Sfx.Play("townbell", Spot(0f, -38f) + Vector3.up * 10.8f, 1f, 70f); }
        }

        // ---- the host ----

        private static readonly Dictionary<int, Vector3> foes = new Dictionary<int, Vector3>();        // the heads of the players
        private static float Quick => Frost.HardOf(Frost.Commander) ? 1.15f : 1f;

        private static void Do(One o, int act) { o.Act = act; o.ActAt = Time.time; o.Judged = o.Sound = false; o.FromX = o.X; o.FromZ = o.Z; tellSoon = true; }
        private static float Flat(float x, float z, Vector3 p) => Mathf.Sqrt((p.x - x) * (p.x - x) + (p.z - z) * (p.z - z));
        private static float YawTo(One o, Vector3 p) => Mathf.Atan2(p.x - o.X, p.z - o.Z) * Mathf.Rad2Deg;
        private static Vector3 Ahead(float yaw) => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;

        /// <summary>One step towards there: around the houses, and in the yard itself just over everything.</summary>
        private static void Go(One o, Vector3 to, float speed, float dt)
        {
            var way = new Vector3(to.x - o.X, 0f, to.z - o.Z);
            float d = way.magnitude, step = Mathf.Min(speed * dt, d);
            if (d < 0.05f) return;
            var p = new Vector3(o.X, 0f, o.Z) + way * (step / d);
            for (int i = 1; i < Ids && o.Id > 0; i++)    // not through each other
            {
                var q = all[i];
                float dx = p.x - q.X, dz = p.z - q.Z, d2 = dx * dx + dz * dz;
                if (i == o.Id || !q.There || q.Dead || d2 > 0.81f || d2 < 0.0001f) continue;
                float l = Mathf.Sqrt(d2), push = (0.9f - l) * 0.5f / l;
                p.x += dx * push; p.z += dz * push;
            }
            var m = Middle;
            if (Flat(p.x, p.z, m) > 6.5f) p = Forest.Around(p, to, 0.45f, step);
            var off = new Vector3(p.x - m.x, 0f, p.z - m.z);
            if (off.magnitude > 120f) p = m + off.normalized * 120f;
            if (new Vector2(p.x - o.X, p.z - o.Z).sqrMagnitude > 1e-6f) o.Yaw = Mathf.MoveTowardsAngle(o.Yaw, Mathf.Atan2(p.x - o.X, p.z - o.Z) * Mathf.Rad2Deg, 540f * dt);
            o.X = p.x; o.Z = p.z;
        }

        private static void Lead(float dt)
        {
            float now = Time.time, t = now - phaseAt;
            if (!leads)                                  // the old host has left: I go on from what I have seen
            {
                leads = true;
                health = part01 * most;
                calls = part01 < 0.33f ? 2 : part01 < 0.66f ? 1 : 0;
                bucklesAt = buckles == 0 ? now + Open + BucklesBack : 0f;
                staggerFor = Missed;
            }
            if (now > nextThink) { nextThink = now + 0.25f; Think(); }
            if (phase == Speech)
            {
                if (t >= 0f && t < 10.8f && Rusk.Act != Speak) { var p = Spot(-1.5f, 1.6f); Rusk.X = p.x; Rusk.Z = p.z; Rusk.Yaw = 0f; Do(Rusk, Speak); }      // before that they gather: see Comes
                if (Rusk.Act == Speak && t > 10.8f) Do(Rusk, Stand);
                if (Rusk.Act == Stand && t > 10.8f && Nearest(Rusk, out _, out var who)) Rusk.Yaw = Mathf.LerpAngle(Rusk.Yaw, YawTo(Rusk, who), 1f - Mathf.Exp(-6f * dt));
                if (Rusk.Act == Stand && t > 12.2f) Do(Rusk, Point);
                if (t > SpeechEnds)
                {
                    for (int i = 1; i < Ids; i++) all[i].Rest = now + UnityEngine.Random.Range(2.5f, 3.3f);      // a moment to get away first
                    Next(Soldiers);
                }
            }
            else
            {
                for (int i = 1; i < Ids; i++) if (all[i].There && !all[i].Dead) Soldier(all[i], dt);
                shown = Alive;
                if (phase == Soldiers)
                {
                    if (Rusk.Act == Point && t > 1.5f) Do(Rusk, Stand);
                    if (shown > 0) allDown = 0f;
                    else if (allDown == 0f) allDown = now;
                    else if (now - allDown > 2.2f) { Next(Boss); Rusk.Rest = now + 1.2f; Do(Rusk, Run); Link.Announce("Her soldiers are down. Now Captain Rusk fights herself!"); }
                }
                if (phase == Boss) RuskLeads(dt);
            }
            if (!Here) return;
            if (now > nextStart) { nextStart = now + 4f; Link.SendOwn("rebel", 0, layout, seed, crowd); }      // for whoever has just come
            if (now > nextSend || tellSoon && now > lastSend + 0.06f) Tell(false);
        }
        private static float allDown;
        private static bool leads;
        private static float campSeen;

        private static void Next(int to) { phase = to; phaseAt = Time.time; allDown = 0f; Tell(true); }

        private static void Think()
        {
            foes.Clear();
            foreach (var kv in Games.Places())
                if (Frost.Sees(PhotonNetwork.CurrentRoom.GetPlayer(kv.Key)) && !Gym.Contains(kv.Value) && Flat(Middle.x, Middle.z, kv.Value) < 400f && !(kv.Key == Me && StaticVariables.killed)) foes[kv.Key] = kv.Value;
            for (int i = 1; i < Ids; i++)
            {
                var o = all[i];
                if (!o.There || o.Dead) continue;
                if (Time.time > o.KeepUntil || !foes.ContainsKey(o.Target)) { o.Target = Nearest(o, out int who, out _) ? who : -1; o.KeepUntil = Time.time + 2f; }
                o.Attacker = false;
            }
            foreach (var kv in foes)                     // the six closest ones go for that player, the others circle
                for (int k = 0; k < AtOnce; k++)
                {
                    One best = null;
                    float near = 1e9f;
                    for (int i = 1; i < Ids; i++)
                    {
                        var o = all[i];
                        if (!o.There || o.Dead || o.Attacker || o.Target != kv.Key) continue;
                        float d = Flat(o.X, o.Z, kv.Value) - (o.Act == Up || o.Act == Strike ? 100f : 0f);
                        if (d < near) { near = d; best = o; }
                    }
                    if (best == null) break;
                    best.Attacker = true;
                }
        }

        private static bool Nearest(One o, out int who, out Vector3 at)
        {
            who = -1; at = Vector3.zero;
            float near = 1e9f;
            foreach (var kv in foes) { float d = Flat(o.X, o.Z, kv.Value); if (d < near) { near = d; who = kv.Key; } }
            return who >= 0 && Head(who, out at);
        }

        /// <summary>Where the head of that player is right now.</summary>
        private static bool Head(int who, out Vector3 at)
        {
            var pm = PlayerManager.instance;
            if (who == Me && pm != null && pm.centerEyeAnchor != null) { at = pm.centerEyeAnchor.transform.position; return true; }
            return Games.HeadOf(who, out at) || foes.TryGetValue(who, out at);
        }

        private static void Soldier(One o, float dt)
        {
            float since = Time.time - o.ActAt;
            Vector3 at = Vector3.zero;
            bool has = o.Target >= 0 && Head(o.Target, out at);
            if (o.Act == Up) { if (has) o.Yaw = Mathf.MoveTowardsAngle(o.Yaw, YawTo(o, at), 90f * dt); if (since > (Frost.HardOf(Frost.Commander) ? 0.55f : 0.7f)) Do(o, Strike); return; }
            if (o.Act == Stagger) { if (since > Flinch) { o.Rest = Time.time + UnityEngine.Random.Range(0.9f, 1.5f); Do(o, Circle); } return; }      // somebody hit him: his strike is off
            if (o.Act == Strike) { if (since > StrikeTime) { o.Rest = Time.time + UnityEngine.Random.Range(1.5f, 2.4f); Do(o, Circle); } return; }
            if (!has) { if (o.Act != Stand) Do(o, Stand); return; }
            float d = Flat(o.X, o.Z, at), speed = (4.7f + 0.15f * (o.Id % 6)) * Quick, ring = 4.8f + 0.4f * (o.Id % 5);
            if (o.Attacker && Time.time > o.Rest)
            {
                if (d < Near && Mathf.Abs(at.y - 1.65f - Floor(o.X, o.Z)) < Step) { Do(o, Up); return; }
                if (d < 1f) { o.Yaw = YawTo(o, at); if (o.Act != Circle) Do(o, Circle); return; }        // right under somebody up in the air
                if (o.Act != Run) Do(o, Run);
                Go(o, at, speed, dt);
                return;
            }
            if (d > ring + 3f) { if (o.Act != Run) Do(o, Run); Go(o, at, speed, dt); return; }
            if (o.Act != Circle) Do(o, Circle);
            float a = Mathf.Atan2(o.X - at.x, o.Z - at.z) + (o.Id % 2 == 0 ? 0.4f : -0.4f);
            Go(o, new Vector3(at.x + Mathf.Sin(a) * ring, 0f, at.z + Mathf.Cos(a) * ring), 2.4f, dt);
            o.Yaw = YawTo(o, at);
        }

        private static void RuskLeads(float dt)
        {
            var o = Rusk;
            float now = Time.time, since = now - o.ActAt;
            bool has = Nearest(o, out int who, out var at);
            if (bucklesAt > 0f && now > bucklesAt) { bucklesAt = 0f; buckles = 7; tellSoon = true; }
            switch (o.Act)
            {
                case Stagger: if (since > staggerFor) { o.Rest = now + 0.5f; Do(o, Stand); } return;
                case Up:                                 // the way of her lunge is fixed: get out of it
                    if (since > (Frost.HardOf(Frost.Commander) ? 0.5f : LungeWait)) { gotSomeone = false; Do(o, Lunge); }
                    return;
                case Lunge:
                {
                    float k = Mathf.Clamp01(since / LungeTime);
                    var p = new Vector3(o.FromX, 0f, o.FromZ) + Ahead(o.Yaw) * (LungeFar * k);
                    if (Flat(p.x, p.z, Middle) > 6.5f) p = Forest.Free(p, 0.45f);
                    o.X = p.x; o.Z = p.z;
                    if (since < LungeTime + LungeSay) return;
                    if (gotSomeone) { o.Rest = now + 0.8f; Do(o, Stand); } else { staggerFor = Missed; Do(o, Stagger); }
                    return;
                }
                case Aim:
                    if (!has && !fixedAim) { o.Rest = now + 0.5f; Do(o, Stand); return; }
                    if (since < AimTime - Fixed) { o.Yaw = Mathf.LerpAngle(o.Yaw, YawTo(o, at), 1f - Mathf.Exp(-8f * dt)); return; }
                    if (!fixedAim) { fixedAim = true; TellAim(0, Chest(at), Fixed); }
                    if (since > AimTime) Fires();
                    return;
                case Shoot:
                    if (shotsLeft > 0)
                    {
                        if (!fixedAim && since > Between - Fixed && has) { fixedAim = true; o.Yaw = YawTo(o, at); TellAim(0, Chest(at), Fixed); }
                        if (since > Between) { if (fixedAim) Fires(); else shotsLeft = 0; }
                        return;
                    }
                    if (since > ShootTime) { o.Rest = now + 0.7f; Do(o, Stand); }
                    return;
                case Point: if (since > 1.2f) Do(o, Stand); return;
            }
            if (calls < 2 && health < most * (calls == 0 ? 0.66f : 0.33f)) { Calls(); return; }
            if (now < o.Rest)                            // she jumps down to the front, or catches her breath
            {
                if (now - phaseAt < 1.2f) Go(o, Spot(-1.5f, 5f), 5.2f, dt);
                else { if (o.Act != Stand) Do(o, Stand); if (has) o.Yaw = Mathf.LerpAngle(o.Yaw, YawTo(o, at), 1f - Mathf.Exp(-6f * dt)); }
                return;
            }
            if (!has) { if (o.Act != Stand) Do(o, Stand); return; }
            float d = Flat(o.X, o.Z, at);
            if (d < LungeFrom) { times = 0; o.Yaw = YawTo(o, at); Do(o, Up); return; }
            if (times < 2) { times++; shotsLeft = health < most * 0.5f ? 3 : 1; fixedAim = false; Do(o, Aim); TellAim(who, Chest(at), AimTime); return; }
            if (o.Act != Run) Do(o, Run);
            Go(o, at, 5.2f * Quick, dt);
        }

        private static Vector3 Chest(Vector3 head) => head + Vector3.down * 0.35f;

        private static void TellAim(int actor, Vector3 at, float time) { Link.SendOwn("rebel", 6, actor, at, time); HeardAim(actor, at, time); }

        private static void Fires()
        {
            shotsLeft--;
            fixedAim = false;
            Vector3 from = Muzzle(), dir = (aimAt - from).normalized;
            Do(Rusk, Shoot);
            Link.SendOwn("rebel", 2, 0, from, dir);
            Bullet(0, from, dir, false);
        }

        private static void Calls()
        {
            calls++;
            Do(Rusk, Point);
            for (int i = 0; i < Called; i++)
            {
                var p = Forest.Free(Middle + Ahead(i * 60f) * 24f, 0.45f);
                int id = top + 1;                        // a new number, or the first free one
                if (id >= Ids) for (id = 1; id < Ids - 1 && all[id].There; id++) { }
                top = Mathf.Max(top, id);
                Put(all[id], p.x, p.z, Mathf.Atan2(Rusk.X - p.x, Rusk.Z - p.z) * Mathf.Rad2Deg, Run);
            }
            Tell(true);
            Link.Announce("Captain Rusk calls six more soldiers!");
        }

        private static void Kill(One o, Vector3 way)
        {
            if (!o.There || o.Dead || o.Id == 0) return;
            Link.SendOwn("rebel", 4, o.Id, way);
            Falls(o, way);
        }

        /// <summary>Somebody hit this one, or says that her lunge got them.</summary>
        private static void Damage(int id, int part, float amount, Vector3 way)
        {
            if (!Fight || id < 0 || id >= Ids || !all[id].There || all[id].Dead) return;
            if (id > 0)
            {
                var o = all[id];
                if (!(amount > 0f)) return;
                float left = o.Left - amount / SoldierHealth;
                if (left < 0.005f) { Kill(o, way); return; }
                Link.SendOwn("rebel", 7, id, left, way);
                Hurt(o, left);
                Do(o, Stagger);
                return;
            }
            if (phase != Boss) return;
            if (part < 0) { gotSomeone = true; return; }
            if (part > 0)
            {
                if (part > 3 || Rusk.Act == Stagger || (buckles & 1 << part - 1) == 0) return;
                buckles &= ~(1 << part - 1);
                tellSoon = true;
                if (buckles != 0) return;
                staggerFor = Open;
                bucklesAt = Time.time + Open + BucklesBack;
                Do(Rusk, Stagger);
                Link.Announce("All three buckles are off! She staggers. Hit her!");
                return;
            }
            if (Rusk.Act != Stagger || !(amount > 0f)) return;
            health -= amount;                            // as much as you can do: there is no limit
            part01 = Mathf.Max(0f, health / most);
            tellSoon = true;
            if (health > 0f) return;
            int time = Mathf.RoundToInt(Time.time - began);
            Link.SendOwn("rebel", 5, 1, time);
            Link.Announce("Captain Rusk is beaten!");
            Won();
        }

        /// <summary>To everyone: who has moved, and at least every 1.5 seconds all of them. What is missing of a soldier's health stands behind the point of what he does. Number -1 = her health, the buckles and how many soldiers are left.</summary>
        private static void Tell(bool sure)
        {
            float now = Time.time;
            nextSend = now + 0.125f;
            lastSend = heard = now;
            tellSoon = false;
            var f = new List<float>();
            void Out()
            {
                f.AddRange(new[] { -1f, part01, buckles, shown, 0f, 0f });
                var d = new object[] { "rebel", 1, phase, now - phaseAt, f.ToArray() };
                if (sure) Link.SendOwn(d); else Link.SendFast(d);
                f.Clear();
            }
            bool any = false;
            foreach (var o in all)
            {
                if (!o.There || o.Dead) continue;
                bool moved = !Gathering && Mathf.Abs(o.X - o.TellX) + Mathf.Abs(o.Z - o.TellZ) > 0.05f || Mathf.Abs(Mathf.DeltaAngle(o.Yaw, o.TellYaw)) > 3f || !Gathering && (o.Act != o.TellAct || now - o.ActAt < 0.5f);
                if (!sure && !moved && now < o.TellAt + 1.4f) continue;
                f.AddRange(new[] { o.Id, o.X, o.Z, o.Yaw, (o.Act > Fall ? Run : o.Act) + (o.Id > 0 ? 0.9f * (1f - o.Left) : 0f), now - o.ActAt });
                o.TellX = o.X; o.TellZ = o.Z; o.TellYaw = o.Yaw; o.TellAct = o.Act; o.TellAt = now;
                any = true;
                if (f.Count >= PerMessage * Each) Out();
            }
            if (f.Count > 0 || !any) Out();
        }

        // ---- what everyone sees ----

        private static void Falls(One o, Vector3 way)
        {
            if (o.Dead) return;
            o.Dead = true;
            o.Act = Fall;
            o.DeadAt = o.ActAt = Time.time;
            o.Sound = false;
            way.y = 0f;
            o.Way = way.sqrMagnitude > 0.0001f ? way.normalized : -Ahead(o.Syaw);
            Sfx.Play(o.Id == 0 ? "rkyell" : "soldhurt", o.Feet + Vector3.up * 1.5f, 0.9f, o.Id == 0 ? 14f : 5f, o.Id == 0 ? 0.8f : 0.9f + o.Id % 5 * 0.06f);
        }

        /// <summary>A soldier was hit and still stands.</summary>
        private static void Hurt(One o, float left)
        {
            o.Left = Mathf.Clamp01(left);
            o.HitAt = Time.time;
            Sfx.Play("soldhurt", o.Feet + Vector3.up * 1.5f, 0.55f, 4f, 1.1f + o.Id % 5 * 0.05f);
        }

        /// <summary>What the host says about the health of this one. For a moment what I have done myself counts more: the host has not heard of it yet.</summary>
        private static bool Heard(One o, float left)
        {
            left = Mathf.Clamp01(left);
            if (left > o.Left && Time.time < o.HitAt + 0.6f) return false;
            bool less = left < o.Left - 0.02f;
            if (!less) o.Left = left;
            return less;
        }

        private static void Won()
        {
            if (phase == Off || phase == Over) return;
            phase = Over;
            phaseAt = Time.time;
            PistolAway();
            Away(bar); bar = null; barFill = null;
            if (line != null) line.SetActive(false);
            if (lane != null) lane.SetActive(false);
            foreach (var o in all) if (o.There && !o.Dead) Falls(o, -Ahead(o.Syaw));
            Sfx.Play("crowdyell", Rusk.Feet + Vector3.up, 1f, 25f);
            Extra.BossNape(Rusk.Feet + Vector3.up * 1.5f, Rusk.Feet);
            Progress.WonFrost(Stat, Name);
        }

        private static GameObject bar, line, lane;
        private static Transform barFill;
        private static TMPro.TextMeshPro sign;
        private static int said = -1;

        internal static void Tick()
        {
            if (models.Length == 0 || all[0] == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (dt <= 0f) return;
            if (!PhotonNetwork.InRoom) { if (Here || phase == Over) Remove(); return; }
            if (wait > 0f)
            {
                if (!Games.Host || !Map || Time.time > wait) { wait = 0f; Plugin.Say("The camp was not ready. Try again in a moment", true); return; }
                if (!Forest.Camp.Up) standsAt = 0f;
                else if (standsAt == 0f) standsAt = Time.time;
                else if (Time.time > standsAt + 1.5f && !StaticVariables.killed && !StaticVariables.grabbed) { wait = 0f; Start(); }
                return;
            }
            if (phase == Off) return;
            if (!Map) { Remove(); return; }
            if (phase == Over) { See(dt); Bullets(dt); if (Time.time - phaseAt > 5f) Remove(); return; }
            if (!Games.Host) leads = false;
            if (Games.Host && Here)
            {
                if (Forest.Camp.Up) campSeen = Time.time;
                if (Forest.Camp.Wanted() != layout || Time.time - campSeen > 15f)      // switched off, or the other size: her yard is not there any more. Other graphics only build it again
                {
                    Dismiss();
                    Plugin.Say("The camp is gone, and Captain Rusk with it", true);
                    return;
                }
            }
            if (Games.Host) Lead(dt);
            else if (Time.time - heard > 12f) { Remove(); return; }
            else foreach (var o in all) if (o.There && !o.Dead && Time.time - o.Seen > 4f && phase != Speech) { Gone(o); o.There = false; }
            See(dt);
            if (phase == Speech) Bell(Time.time - phaseAt + Gather);
            Bullets(dt);
            var pm = PlayerManager.instance;
            if (!Here || pm == null || pm.player == null || pm.centerEyeAnchor == null) return;
            Vector3 head = pm.centerEyeAnchor.transform.position;
            Show(head);
            Bars(head, dt);
            Judge(pm, head);
            Cut(pm);
            Pistol(pm);
            BackToYard(pm, head);
        }

        // ---- how they stand and move: the same angles as pose() in rebels.c ----

        private const string Joints = "bhufevgK1324567";                     // who hangs on whom: Holder
        private const string Holder = "-bbufbvg-1-2bbb";                     // - = on the figure itself
        private static int J(char g) => Joints.IndexOf(g);
        private static readonly Vector3[] now1 = new Vector3[15];
        private static void Q(char g, float x, float y = 0f, float z = 0f) => now1[J(g)] = new Vector3(x, y, z);
        private static float Sm(float t) => Mathf.SmoothStep(0f, 1f, t);
        private static float Hips(One o) => o.Id == 0 ? 1.03f : 0.95f;
        private static string LookOf(int id) => id == 0 ? "rusk" : "sold" + (id - 1) % Looks;

        private static float Pose(int act, float t, float ph)
        {
            float up = 0f, s, c, k;
            Array.Clear(now1, 0, now1.Length);
            Q('u', 3f, 0f, 5f); Q('f', -10f); Q('e', 12f); Q('v', 3f, 0f, -5f); Q('g', -10f); Q('K', 12f); Q('1', -2f, 0f, 2f); Q('3', 4f); Q('2', 2f, 0f, -2f); Q('4', 4f);
            if (act == Stand) { Q('b', Mathf.Sin(1.6f * t + ph) * 0.8f); Q('h', 0f, 5f * Mathf.Sin(0.7f * t + ph)); }
            else if (act == Walk)
            {
                s = Mathf.Sin(ph); c = Mathf.Cos(ph);
                Q('1', -4f - 25f * s, 0f, 2f); Q('3', 7f + 40f * Mathf.Max(0f, c)); Q('2', -4f + 25f * s, 0f, -2f); Q('4', 7f + 40f * Mathf.Max(0f, -c));
                Q('b', 3f, 5f * s); Q('h', -2f, -4f * s); Q('u', 20f * s - 4f, 0f, 6f); Q('f', -20f); Q('e', 14f); Q('v', -22f * s - 4f, 0f, -6f); Q('g', -22f);
                up = 0.03f * Mathf.Abs(c) - 0.025f;
            }
            else if (act == Leap)                        // up with the arms, the knees to the chest, and the legs down again before she lands
            {
                k = Sm(t / 0.22f) * (1f - 0.75f * Sm((t - 1.05f) / 0.4f));
                Q('1', -78f * k, 0f, 5f); Q('3', 20f + 82f * k); Q('2', -52f * k, 0f, -5f); Q('4', 20f + 74f * k); Q('b', 16f * k); Q('h', -10f * k);
                Q('u', 34f * k, 0f, 58f * k + 8f); Q('f', -34f); Q('e', 30f); Q('v', 34f * k, 0f, -58f * k - 8f); Q('g', -34f);
            }
            else if (act == Land)                        // deep in the knees
            {
                up = -0.34f;
                Q('1', -64f, 0f, 6f); Q('3', 98f); Q('2', -40f, 0f, -6f); Q('4', 92f); Q('b', 26f); Q('h', -16f); Q('u', 26f, 0f, 26f); Q('f', -40f); Q('e', 30f); Q('v', 26f, 0f, -26f); Q('g', -40f);
            }
            else if (act == Run || act == Circle)
            {
                k = act == Run ? 1f : 0.45f; s = Mathf.Sin(ph); c = Mathf.Cos(ph);
                Q('1', -10f * k - 40f * k * s, 0f, 2f); Q('3', 12f + 62f * k * Mathf.Max(0f, c)); Q('2', -10f * k + 40f * k * s, 0f, -2f); Q('4', 12f + 62f * k * Mathf.Max(0f, -c));
                Q('b', 11f * k, 7f * k * s); Q('h', -8f * k, -5f * k * s);
                up = 0.05f * k * Mathf.Abs(c) - 0.03f * k;
                Q('u', 36f * s - 8f, 0f, 8f); Q('f', -78f); Q('e', 25f); Q('v', -36f * s - 8f, 0f, -8f); Q('g', -78f);
                if (act == Circle) { Q('u', -42f + 6f * s, 0f, 10f); Q('f', -55f); Q('e', 40f); Q('v', -30f - 6f * s, 0f, -14f); Q('g', -70f); }
            }
            else if (act == Up || act == Strike || act == Lunge)
            {
                k = act == Up ? Sm(t / 0.3f) : act == Strike ? 1f - Sm(t / 0.12f) : 0f;
                up = -0.05f;
                Q('1', 16f, 0f, 4f); Q('3', 16f); Q('2', -26f, 0f, -4f); Q('4', 20f);
                Q('u', -55f - 105f * k, 0f, 12f * k); Q('f', -18f - 34f * k); Q('e', 75f - 10f * k); Q('v', -38f, 0f, -16f); Q('g', -62f); Q('b', 12f - 20f * k, -14f * k + 10f * (1f - k)); Q('h', -6f + 10f * k, 8f * k);
                if (act == Lunge)
                {
                    up = -0.16f;
                    Q('b', 26f, 12f); Q('h', -22f, -8f); Q('u', -100f, 0f, 4f); Q('f', -4f); Q('e', 94f); Q('v', 48f, 0f, -20f); Q('g', -20f); Q('1', 42f, 0f, 3f); Q('3', 8f); Q('2', -62f, 0f, -3f); Q('4', 48f);
                }
            }
            else if (act == Speak)
            {
                Q('u', -48f + 16f * Mathf.Sin(2.1f * t), 0f, 14f + 8f * Mathf.Sin(1.3f * t)); Q('f', -62f + 24f * Mathf.Sin(3.3f * t)); Q('v', 22f, 0f, -34f); Q('g', -78f, 0f, 62f); Q('K', 60f);
                Q('b', 2f * Mathf.Sin(1.7f * t), 6f * Mathf.Sin(0.9f * t)); Q('h', 4f * Mathf.Sin(3.1f * t), 10f * Mathf.Sin(0.8f * t));
            }
            else if (act == Point)
            {
                k = Sm(t / 0.25f);
                Q('u', -94f * k, 0f, 2f); Q('f', -4f); Q('e', 94f); Q('b', 9f * k, -8f * k); Q('h', -6f * k, 6f * k); Q('2', -20f * k, 0f, -3f); Q('4', 16f * k); Q('v', 26f, 0f, -24f); Q('g', -66f, 0f, 30f);
            }
            else if (act == Stagger)
            {
                up = -0.1f; s = 8f * Mathf.Sin(2.4f * t);
                Q('b', 26f + 5f * Mathf.Sin(3f * t), 6f * Mathf.Sin(2.2f * t), 5f * Mathf.Sin(2.6f * t)); Q('h', 22f + 8f * Mathf.Sin(2.6f * t), 0f, 8f * Mathf.Sin(2f * t));
                Q('u', -34f + s, 0f, 10f); Q('f', -20f); Q('v', -30f - s, 0f, -12f); Q('g', -26f); Q('1', -34f, 0f, 8f); Q('3', 40f); Q('2', -26f, 0f, -8f); Q('4', 38f);
            }
            else if (act == Aim || act == Shoot)
            {
                k = act == Shoot ? 26f * (1f - Sm(t / 0.25f)) : 0f;
                Q('v', -90f - k, 0f, 4f); Q('g', -3f); Q('K', 93f); Q('u', 20f, 0f, 22f); Q('f', -40f); Q('b', 2f, 16f); Q('h', 0f, -14f); Q('1', 12f, 0f, 6f); Q('2', -14f, 0f, -4f);
            }
            else if (act == Fall) { Q('u', -120f, 0f, 14f); Q('v', -120f, 0f, -14f); Q('3', 25f); Q('4', 25f); }
            return up;
        }

        private static bool Dress(One o)
        {
            var pet = Model(LookOf(o.Id));
            var mat = pet != null ? Pets.Paint(pet) : null;
            if (mat == null) return false;               // not ready yet, again next frame
            o.Go = new GameObject("DoggoLeveling_Rebel" + o.Id);
            Vector3 Pivot(char g) => pet.Pivots.TryGetValue(g, out var v) ? v : Vector3.zero;
            for (int i = 0; i < Joints.Length; i++)
            {
                char g = Joints[i], up = Holder[i];
                if (!pet.Parts.Exists(x => x.Group == g)) continue;
                var part = new GameObject(g.ToString());
                part.transform.SetParent(up != '-' && o.Part.TryGetValue(up, out var on) ? on : o.Go.transform, false);
                part.transform.localPosition = Pivot(g) - (up != '-' ? Pivot(up) : Vector3.zero);
                part.AddComponent<MeshFilter>().sharedMesh = Pets.Shape(pet, g);
                var look = part.AddComponent<MeshRenderer>();
                look.sharedMaterial = mat;
                Detail.Dress(look);
                o.Part[g] = part.transform;
            }
            return true;
        }

        private static void See(float dt)
        {
            float now = Time.time;
            int made = 0;
            if (phase == Speech) AllCome(now - phaseAt + Gather);
            foreach (var o in all)
            {
                if (!o.There) continue;
                if (o.Waits) { if (o.Go != null) Gone(o); continue; }
                if (o.Go == null) { if (made >= 4 || !Dress(o)) continue; made++; }
                float t = now - o.ActAt, bx = o.Sx, bz = o.Sz, ease = 1f - Mathf.Exp(-12f * dt);
                if (!o.Dead)
                {
                    if ((o.X - o.Sx) * (o.X - o.Sx) + (o.Z - o.Sz) * (o.Z - o.Sz) > 64f) { bx = o.Sx = o.X; bz = o.Sz = o.Z; }
                    o.Sx += (o.X - o.Sx) * ease;
                    o.Sz += (o.Z - o.Sz) * ease;
                    o.Syaw = Mathf.LerpAngle(o.Syaw, o.Yaw, ease);
                }
                o.Sh += ((Gathering ? o.High : Floor(o.Sx, o.Sz)) - o.Sh) * (Gathering && o.Id == 0 ? 1f - Mathf.Exp(-30f * dt) : ease);
                float gone = Mathf.Sqrt((o.Sx - bx) * (o.Sx - bx) + (o.Sz - bz) * (o.Sz - bz));
                o.Legs += gone * (o.Act == Walk ? o.Id == 0 ? 3.7f : 3.9f : o.Id == 0 ? 2.5f : 2.9f);
                if (o.Act == Leap && !o.Sound) { o.Sound = true; Sfx.Play("swordswing", o.Feet + Vector3.up, 0.7f, 14f, 0.6f); }
                if (o.Act == Land && !o.Sound && o.High < 1f) { o.Sound = true; Sfx.Play("thud", o.Feet, 0.9f, 16f, 1.1f); for (int i = 0; i < 4; i++) Bits.AddBit("bdust", o.Feet + Ahead(i * 90f) * 0.5f, Ahead(i * 90f) * 1.2f + Vector3.up * 0.5f, 0.9f, 0.4f, 1.2f, false); }
                float lift = Pose(o.Act, t, o.Act == Stand ? o.Id * 1.7f : o.Legs), soft = 1f - Mathf.Exp((o.Act == Strike || o.Act == Lunge ? -30f : -14f) * dt);
                o.Lift += (lift - o.Lift) * soft;
                for (int i = 0; i < now1.Length; i++) o.Turn[i] += (now1[i] - o.Turn[i]) * soft;
                for (int i = 0; i < Joints.Length; i++) if (o.Part.TryGetValue(Joints[i], out var tr) && tr != null) tr.localRotation = Quaternion.Euler(o.Turn[i]);
                if (o.Part.TryGetValue('b', out var body)) { var hip = Vector3.up * Hips(o); body.localPosition = hip + Vector3.up * o.Lift - body.localRotation * hip; }      // it turns around the hips
                var pet = Model(LookOf(o.Id));
                foreach (char g in "12") if (o.Part.TryGetValue(g, out var leg)) leg.localPosition = pet.Pivots[g] + Vector3.up * o.Lift;
                if (o.Id == 0) for (int i = 0; i < 3; i++) if (o.Part.TryGetValue("567"[i], out var bk)) { bool on = (buckles >> i & 1) != 0; if (bk.gameObject.activeSelf != on) bk.gameObject.SetActive(on); }
                if (!o.Dead) { o.Go.transform.SetPositionAndRotation(o.Feet, Quaternion.Euler(0f, o.Syaw, 0f)); o.Go.transform.localScale = Vector3.one; continue; }
                float k = Mathf.Clamp01(t / 0.55f), sink = Mathf.Clamp01((t - 2.2f) / 0.8f);        // over, away from the hit; then it sinks and gets small
                if (t > 3f) { Gone(o); o.There = false; continue; }
                o.Go.transform.SetPositionAndRotation(o.Feet + Vector3.down * (0.35f * sink), Quaternion.AngleAxis(88f * k * k, Vector3.Cross(Vector3.up, o.Way)) * Quaternion.Euler(0f, o.Syaw, 0f));
                o.Go.transform.localScale = Vector3.one * Mathf.Max(0.02f, 1f - sink);
                if (k >= 1f && !o.Sound) { o.Sound = true; Sfx.Play("thud", o.Feet, 0.5f, 4f, 1.3f); Bits.AddBit("bdust", o.Feet + o.Way, new Vector3(0f, 0.5f, 0f), 0.8f, 0.4f, 1.1f, false); }
            }
        }

        private static Vector3 Muzzle() => Rusk.Part.TryGetValue('K', out var k) && k != null && (Rusk.Act == Aim || Rusk.Act == Shoot) ? k.TransformPoint(new Vector3(0f, 0.055f, 0.34f))
            : new Vector3(Rusk.X, Floor(Rusk.X, Rusk.Z), Rusk.Z) + Quaternion.Euler(0f, Rusk.Yaw, 0f) * new Vector3(-0.28f, 1.6f, 0.9f);

        /// <summary>What she says, the red line, the way of her lunge, her health.</summary>
        private static void Show(Vector3 head)
        {
            var o = Rusk;
            float now = Time.time, t = now - phaseAt;
            Vector3 mouth = o.Feet + Vector3.up * 1.85f;
            int say = -1;
            if (phase == Speech) for (int i = 0; i < SayAt.Length; i++) if (t >= SayAt[i]) say = i;
            if (say != said)
            {
                bool yell = say == Says.Length - 1;
                if (sign == null) sign = Extra.NewSign();
                if (sign != null) { sign.fontSize = yell ? 4.6f : 3f; sign.text = say < 0 ? "" : yell ? "<color=#FF5A3C><b>" + Says[say] + "</b></color>" : Says[say]; }
                if (say >= 0 && say != 4) Sfx.Play(yell ? "rkyell" : "rkspeech", mouth, 1f, yell ? 25f : 10f, yell ? 1f : UnityEngine.Random.Range(0.92f, 1.08f));
                said = say;
            }
            if (sign != null && say >= 0) { Vector3 p = o.Feet + Vector3.up * 2.7f; sign.transform.SetPositionAndRotation(p, Quaternion.LookRotation(p - head)); }
            if (phase == Speech && t > 13.2f && !shouted) { shouted = true; Sfx.Play("crowdyell", Spot(0f, 13f) + Vector3.up * 1.5f, 1f, 20f); Plugin.Show("Your flare gun is a pistol now! Your blades work too"); }
            if (phase == Speech && t < 5f) shouted = false;

            bool aims = phase == Boss && now < aimEnds && o.Act != Stagger && !o.Dead;
            if (aims && line == null) line = Thing("rk_aim");
            if (line != null)
            {
                if (line.activeSelf != aims) line.SetActive(aims);
                if (aims)
                {
                    if (aimOn > 0 && Head(aimOn, out var on)) aimAt = Chest(on);
                    Vector3 from = Muzzle(), way = aimAt - from;
                    float wide = aimOn > 0 ? 0.012f : 0.024f;
                    line.transform.SetPositionAndRotation(from, Quaternion.LookRotation(way));
                    line.transform.localScale = new Vector3(wide, wide, Mathf.Min(way.magnitude + 3f, 120f));
                }
            }
            bool lunges = phase == Boss && (o.Act == Up || o.Act == Lunge && now - o.ActAt < LungeTime);
            if (lunges && lane == null) lane = Thing("rk_lane");
            if (lane != null)
            {
                if (lane.activeSelf != lunges) lane.SetActive(lunges);
                if (lunges) { lane.transform.SetPositionAndRotation(new Vector3(o.FromX, Floor(o.FromX, o.FromZ) + 0.05f, o.FromZ), Quaternion.Euler(0f, o.Yaw, 0f)); lane.transform.localScale = new Vector3(1.8f, 1f, LungeFar); }
            }
            if (o.Act == Point && phase == Boss && !o.Sound) { o.Sound = true; Sfx.Play("rkyell", mouth, 1f, 25f); }
            if (phase != Boss) return;
            if (bar == null) { bar = Frost.Bar("C2502E", out barFill); if (bar == null) return; bar.transform.localScale = Vector3.one * 0.2f; }
            Vector3 top = o.Feet + Vector3.up * 2.6f;
            bar.transform.SetPositionAndRotation(top, Quaternion.LookRotation(top - head));
            Frost.Left = part01;
            barFill.localScale = new Vector3(Mathf.Clamp(part01, 0.001f, 1f), 1f, 1f);
        }

        // ---- the bars over the soldiers: all of them in one shape, so they are one thing to draw ----

        private const int MostBars = 40;
        private const float BarFar = 24f;
        private static GameObject bars;
        private static Mesh barShape;
        private static Material barPaint;
        private static readonly Vector3[] barAt = new Vector3[MostBars * 12];
        private static readonly Color32[] barColour = new Color32[MostBars * 12];
        private static readonly float[] barWay = new float[Ids];
        private static readonly One[] barOf = new One[Ids];
        private static int barsWere;

        private static bool MakeBars()
        {
            if (barPaint == null) barPaint = Air.Plain("Sprites/Default", null, 3001);
            if (barPaint == null) return false;
            if (barShape == null)
            {
                var t = new int[MostBars * 18];
                for (int i = 0; i < MostBars * 3; i++) { int o = i * 4, q = i * 6; t[q] = o; t[q + 1] = o + 1; t[q + 2] = o + 2; t[q + 3] = o; t[q + 4] = o + 2; t[q + 5] = o + 3; }
                barShape = new Mesh { name = "DoggoLeveling_Bars", hideFlags = HideFlags.HideAndDontSave };
                barShape.MarkDynamic();
                barShape.vertices = barAt; barShape.uv = new Vector2[barAt.Length]; barShape.colors32 = barColour; barShape.triangles = t;
                barShape.bounds = new Bounds(Vector3.zero, Vector3.one * 18000f);      // always in sight
            }
            bars = new GameObject("DoggoLeveling_RebelBars");
            bars.AddComponent<MeshFilter>().sharedMesh = barShape;
            var r = bars.AddComponent<MeshRenderer>();
            r.sharedMaterial = barPaint; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            barsWere = MostBars;
            return true;
        }

        private static void Bars(Vector3 eye, float dt)
        {
            int n = 0;
            for (int i = 1; i < Ids && Fight; i++)
            {
                var o = all[i];
                if (!o.There || o.Dead || o.Go == null) continue;
                if (Time.time > o.HitAt + 0.3f) o.Pale = Mathf.MoveTowards(o.Pale, o.Left, 1.2f * dt);      // the pale piece waits a moment, then it follows
                float d = Vector3.Distance(eye, o.Feet + Vector3.up * 2.05f);
                if (d > BarFar) continue;
                barWay[n] = d; barOf[n++] = o;
            }
            if (n == 0) { if (bars != null && bars.activeSelf) bars.SetActive(false); return; }
            if (bars == null && !MakeBars()) return;
            if (!bars.activeSelf) bars.SetActive(true);
            Array.Sort(barWay, barOf, 0, n);
            n = Mathf.Min(n, MostBars);
            for (int i = 0; i < n; i++)                  // the farthest first: the near ones are drawn over them
            {
                var o = barOf[n - 1 - i];
                float d = barWay[n - 1 - i], big = Mathf.Clamp(d / 10f, 1f, 1.5f), w = 0.28f * big, h = 0.032f * big, edge = 0.012f * big, seen = Mathf.Clamp01((BarFar - d) / 5f);
                Vector3 at = o.Feet + Vector3.up * (2.05f + 0.05f * big), z = (eye - at).normalized, x = Vector3.Cross(z, Vector3.up).normalized, y = Vector3.Cross(x, z);      // x goes to my right: the bar gets shorter towards the left
                Box(i * 3, at, x, y, -w - edge, w + edge, h + edge, new Color32(0x12, 0x16, 0x20, (byte)(215f * seen)));
                Box(i * 3 + 1, at, x, y, -w, -w + 2f * w * o.Pale, h, new Color32(0xFF, 0xF0, 0xD0, (byte)(235f * seen)));
                Box(i * 3 + 2, at, x, y, -w, -w + 2f * w * o.Left, h, o.Left > 0.66f ? new Color32(0x6F, 0xC2, 0x4A, (byte)(255f * seen)) : o.Left > 0.33f ? new Color32(0xE8, 0xA8, 0x38, (byte)(255f * seen)) : new Color32(0xDC, 0x46, 0x2E, (byte)(255f * seen)));
            }
            for (int i = n * 12; i < barsWere * 12; i++) barAt[i] = new Vector3(0f, -50f, 0f);
            barsWere = n;
            barShape.vertices = barAt;
            barShape.colors32 = barColour;
        }
        private static void Box(int k, Vector3 at, Vector3 x, Vector3 y, float from, float to, float h, Color32 c)
        {
            k *= 4;
            barAt[k] = at + x * from - y * h; barAt[k + 1] = at + x * from + y * h; barAt[k + 2] = at + x * to + y * h; barAt[k + 3] = at + x * to - y * h;
            barColour[k] = barColour[k + 1] = barColour[k + 2] = barColour[k + 3] = c;
        }

        private static bool shouted;
        private static Vector3 aimAt;
        private static int aimOn;                        // > 0: the line follows this player
        private static float aimEnds;
        private static void HeardAim(int actor, Vector3 at, float time) { aimOn = actor; aimAt = at; aimEnds = Time.time + time; }

        // ---- what hits me ----

        private static void Judge(PlayerManager pm, Vector3 head)
        {
            if (!Fight) return;
            var body = pm.player.GetComponent<CharacterController>();
            float feet = body != null ? body.bounds.min.y : head.y - 1.65f;
            foreach (var o in all)
            {
                if (!o.There || o.Dead) continue;
                float t = Time.time - o.ActAt;
                bool level = Mathf.Abs(feet - o.Sh) < Step;
                if (o.Act == Strike && o.Id > 0 && !o.Judged)
                {
                    o.Judged = true;
                    Vector3 to = new Vector3(head.x - o.Sx, 0f, head.z - o.Sz);
                    Sfx.Play("swordswing", o.Feet + Vector3.up * 1.4f, 0.8f, 3f, UnityEngine.Random.Range(0.92f, 1.1f));
                    if (level && to.magnitude < StrikeReach && Vector3.Angle(to, Ahead(o.Syaw)) < 65f) HurtMe("A soldier got you");
                }
                if (o.Act != Lunge || o.Id != 0) continue;
                if (!o.Sound) { o.Sound = true; Sfx.Play("swordswing", o.Feet + Vector3.up * 1.4f, 1f, 9f, 0.8f); }
                if (o.Judged || !level || t > LungeTime + 0.1f) continue;
                Vector3 from = new Vector3(o.FromX, head.y, o.FromZ), way = Ahead(o.Yaw);
                float k = Mathf.Clamp(Vector3.Dot(head - from, way), 0f, Mathf.Min(LungeFar, LungeFar * t / LungeTime + 1f));      // as far as she has come
                if (Vector3.Distance(from + way * k, head) > LungeWide || !HurtMe("Captain Rusk got you with her sabre")) continue;
                o.Judged = true;
                if (Games.Host) Damage(0, -1, 0f, way); else Link.SendOwn("rebel", 3, 0, -1, 0f, way);
            }
        }

        private static float safeUntil, aliveSince;
        private static bool died;

        /// <summary>The same as a hit from the other bosses.</summary>
        private static bool HurtMe(string how)
        {
            var pm = PlayerManager.instance;
            if (Time.time < safeUntil || StaticVariables.killed || StaticVariables.grabbed || pm == null || Gym.Inside || !Fight) return false;
            safeUntil = Time.time + 8f;
            died = true;
            aliveSince = Time.time;
            Plugin.Show(how);
            Records.ByBoss();
            if (pm.loadCurrentScene != null) pm.loadCurrentScene.ResetPlayer();
            return true;
        }

        /// <summary>Who was killed comes back to the yard: to the place that is farthest from all of them.</summary>
        private static void BackToYard(PlayerManager pm, Vector3 head)
        {
            if (StaticVariables.killed) { died = true; aliveSince = Time.time; return; }
            if (!died || Time.time < aliveSince + 1.5f) return;
            died = false;
            if (!Fight || Gym.Inside || Flat(Middle.x, Middle.z, head) < 60f) return;
            Vector3 best = Middle;
            float most1 = -1f;
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = Forest.Free(Middle + Ahead(i * 45f) * 20f, 0.8f);
                float near = 1e9f;
                foreach (var o in all) if (o.There && !o.Dead) near = Mathf.Min(near, Flat(o.X, o.Z, p));
                if (near > most1) { most1 = near; best = p; }
            }
            Admin.Place(best, true);
        }

        // ---- what I hit ----

        private static readonly float[] nextCut = new float[2];
        private static float nextThrown, nextTip;

        /// <summary>Does this bit of a way go through this one? How far along it is the first touch.</summary>
        private static bool Touch(One o, Vector3 a, Vector3 b, float wide, out float far)
        {
            far = 0f;
            if (!o.There || o.Dead || o.Id == 0 && phase != Boss) return false;
            Vector3 ab = b - a, feet = o.Feet;
            float flat = ab.x * ab.x + ab.z * ab.z, k = flat > 1e-6f ? Mathf.Clamp01(((feet.x - a.x) * ab.x + (feet.z - a.z) * ab.z) / flat) : 0.5f;
            Vector3 p = a + ab * k;
            far = k * ab.magnitude;
            return (p.x - feet.x) * (p.x - feet.x) + (p.z - feet.z) * (p.z - feet.z) < wide * wide && p.y > feet.y - 0.1f && p.y < feet.y + (o.Id == 0 ? 2.05f : 1.8f) + 0.1f;
        }

        private static void Tells(int id, int part, float amount, Vector3 way) { if (Games.Host) Damage(id, part, amount, way); else Link.SendOwn("rebel", 3, id, part, amount, way); }

        /// <summary>Something of mine hit this one. I see it at once; the host says it to the others.</summary>
        private static void Hit(One o, int part, float amount, Vector3 way, Vector3 at)
        {
            Bits.AddBit("bspark", at, UnityEngine.Random.insideUnitSphere + Vector3.up * 2f, 0.4f, 0.2f, 0.02f, true);
            if (o.Id > 0)
            {
                Tells(o.Id, 0, amount, way);
                if (Games.Host) return;
                float left = o.Left - amount / SoldierHealth;
                if (left < 0.005f) Falls(o, way); else Hurt(o, left);
                return;
            }
            if (part > 0) { Sfx.Play("tink", at, 1f, 8f, 1.3f); Plugin.Show("A buckle is off!"); Tells(0, part, amount, way); return; }
            if (o.Act == Stagger) { Sfx.Play("soldhurt", at, 1f, 8f, 0.85f); Tells(0, 0, amount, way); return; }
            Sfx.Play("swordclang", at, 0.9f, 8f, UnityEngine.Random.Range(0.9f, 1.1f));
            if (Time.time > nextTip) { nextTip = Time.time + 6f; Plugin.Show("Dodge her lunge, or shoot the three buckles off her coat!"); }
        }

        private static void Cut(PlayerManager pm)
        {
            for (int h = 0; h < 2 && Fight; h++)
            {
                if (Cuts.Force(h) < 40 || !Cuts.Edge(pm, h, out var edge)) continue;
                int force = Cuts.Force(h);
                Vector3 c = edge[2], out1 = edge[4] - c;
                foreach (var o in all)
                {
                    if (o.Id == 0 && Time.time < nextCut[h] || !Touch(o, c - out1, c + out1, 0.75f, out _)) continue;
                    if (o.Id == 0) nextCut[h] = Time.time + 0.5f;
                    else                                 // a cut counts when the blade goes in, not while it stays there
                    {
                        bool fresh = Time.time > (h == 0 ? o.Cut0 : o.Cut1) + 0.15f;
                        if (h == 0) o.Cut0 = Time.time; else o.Cut1 = Time.time;
                        if (!fresh) continue;
                    }
                    if (o.Id > 0 || o.Act == Stagger) Cuts.Done(pm, h, force, o.Id == 0 ? Cuts.Weak : 1);
                    Hit(o, 0, force, new Vector3(o.Sx - pm.centerEyeAnchor.transform.position.x, 0f, o.Sz - pm.centerEyeAnchor.transform.position.z), c);
                }
            }
        }

        /// <summary>My boomerang or thunder spear came by here.</summary>
        internal static void Thrown(Vector3 p, float reach, int amount)
        {
            if (!Fight) return;
            foreach (var o in all)
            {
                if (!o.There || o.Dead || o.Id == 0 && (phase != Boss || Time.time < nextThrown) || o.Id > 0 && amount < SoldierHealth && Time.time < o.Struck) continue;
                Vector3 c = o.Feet + Vector3.up * Mathf.Clamp(p.y - o.Sh, 0f, 1.8f);
                if (Vector3.Distance(c, p) > reach + BodyWide) continue;
                if (o.Id == 0) nextThrown = Time.time + 0.4f; else o.Struck = Time.time + 0.4f;
                Hit(o, 0, amount, o.Feet - p, c);
            }
        }

        /// <summary>Does this bit of a way go through him or one of his men? For the thunder spears.</summary>
        internal static bool Touches(Vector3 from, Vector3 to, out Vector3 at)
        {
            at = to;
            if (!Fight) return false;
            foreach (var o in all)
            {
                if (!o.There || o.Dead || o.Id == 0 && phase != Boss) continue;
                var way = to - from;
                float t = way.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(o.Feet + Vector3.up * 0.9f - from, way) / way.sqrMagnitude) : 0f;
                var p = from + way * t;
                if (Vector3.Distance(p, o.Feet + Vector3.up * Mathf.Clamp(p.y - o.Feet.y, 0f, 1.8f)) < BodyWide + 0.1f) { at = p; return true; }
            }
            return false;
        }

        internal static bool AimFor(Vector3 start, Vector3 dir, float far, out Vector3 found)
        {
            found = Vector3.zero;
            bool any = false;
            float least = 0.8f;
            foreach (var o in all)
            {
                if (!Fight || !o.There || o.Dead || o.Id == 0 && phase != Boss) continue;
                Vector3 p = o.Feet + Vector3.up * 1.2f, way = p - start;
                if (way.magnitude > far || Vector3.Dot(way.normalized, dir) < least) continue;
                least = Vector3.Dot(way.normalized, dir);
                found = p;
                any = true;
            }
            return any;
        }

        // ---- the pistol: it is there instead of the flare gun ----

        private static System.Reflection.FieldInfo fGun, fMouth;
        private static NetworkFlareGun gun;
        private static GameObject pistol;
        private static readonly List<Renderer> hidden = new List<Renderer>();
        private static int ammo = Mag;
        private static float nextShot, reload, nextGun, gasWas, bladesWas;
        private static bool saidEmpty;

        private sealed class Other { internal NetworkFlareGun Gun; internal GameObject Pistol; }
        private static readonly List<Other> others = new List<Other>();
        private static float nextOthers;

        /// <summary>The flare guns of the others are pistols too.</summary>
        private static void OtherPistols()
        {
            if (Time.time > nextOthers)
            {
                nextOthers = Time.time + 1f;
                foreach (var g in Lists.Of<NetworkFlareGun>(1f))
                    if (g.photonView != null && !g.photonView.IsMine && !others.Exists(x => x.Gun == g)) others.Add(new Other { Gun = g });
                foreach (var o in others)
                {
                    var look = o.Gun != null ? Safe.Get<GameObject>(o.Gun, fGun) : null;
                    if (look != null && o.Pistol != null) foreach (var r in look.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; hidden.Add(r); }
                }
            }
            for (int i = others.Count - 1; i >= 0; i--)
            {
                var o = others[i];
                if (o.Gun == null) { Away(o.Pistol); others.RemoveAt(i); continue; }
                var look = Safe.Get<GameObject>(o.Gun, fGun);
                var mouth = Safe.Get<GameObject>(o.Gun, fMouth);
                bool on = look != null && mouth != null && look.activeInHierarchy;
                if (on && o.Pistol == null) o.Pistol = Thing("rk_pistol");
                if (o.Pistol == null) continue;
                if (o.Pistol.activeSelf != on) o.Pistol.SetActive(on);
                if (!on) continue;
                Vector3 e = mouth.transform.position, way = (e - look.transform.position + (mouth.transform.TransformPoint(Vector3.up) - e) * 0.25f).normalized;       // the game shoots from a metre in front of the hand
                o.Pistol.transform.SetPositionAndRotation(e - way * 1.02f, Quaternion.LookRotation(way));
            }
        }

        private static bool BeforeFlare(MonoBehaviour __instance)
        {
            try
            {
                if (!Fight || Gym.Inside) return true;
                if (!(__instance is NetworkFlareGun n)) return false;
                if (n.photonView != null && !n.photonView.IsMine) return true;       // somebody else's
                gun = n;
                return false;
            }
            catch (Exception e) { Safe.WarnOnce("pistol", "pistol: " + e.Message); return true; }
        }

        private static void PistolAway()
        {
            Away(pistol);
            pistol = null;
            foreach (var o in others) Away(o.Pistol);
            others.Clear();
            foreach (var r in hidden) if (r != null) r.enabled = true;
            hidden.Clear();
        }

        private static void Pistol(PlayerManager pm)
        {
            if (!Fight || Gym.Inside) { if (pistol != null || others.Count > 0) PistolAway(); return; }
            OtherPistols();
            var old = gun != null ? Safe.Get<GameObject>(gun, fGun) : null;
            if (old == null) old = pm.flareGun;
            bool out1 = old != null && old.activeInHierarchy;
            if (pistol == null && out1) pistol = Thing("rk_pistol");
            if (pistol == null) return;
            if (pistol.activeSelf != out1) pistol.SetActive(out1);
            float gas = StaticVariables.leftGas + StaticVariables.rightGas, blades = StaticVariables.leftBladeHealth + StaticVariables.rightBladeHealth;
            if (gas > gasWas + 20f || blades > bladesWas + 0.5f) { if (ammo < Mag) Sfx.Me("reload", 0.6f, 1.2f); ammo = Mag; saidEmpty = false; }      // a refill is good for the pistol, too
            gasWas = gas; bladesWas = blades;
            if (!out1) return;
            if (Time.time > nextGun)
            {
                nextGun = Time.time + 0.3f;
                foreach (var r in old.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; hidden.Add(r); }
            }
            if (pm.leftHandAnchor == null || pm.rightHandAnchor == null) return;
            bool left = (old.transform.position - pm.leftHandAnchor.position).sqrMagnitude < (old.transform.position - pm.rightHandAnchor.position).sqrMagnitude;
            var hand = left ? pm.leftHandAnchor : pm.rightHandAnchor;
            pistol.transform.SetPositionAndRotation(hand.position, hand.rotation);
            if (Menus.Open || StaticVariables.killed || StaticVariables.grabbed) return;
            if (ammo < Mag && hand.forward.y < -0.7f)    // held down: it is loaded again
            {
                if (reload <= 0f) { reload = Time.time + ReloadTime; Sfx.Me("reload", 0.5f, 0.8f); }
                else if (Time.time > reload) { reload = 0f; ammo = Mag; saidEmpty = false; Sfx.Me("reload", 0.6f, 1.2f); Bits.Buzz(left, 0.4f, 0.1f); }
            }
            else reload = 0f;
            if (!OVRInput.GetDown(left ? Raw.LIndexTrigger : Raw.RIndexTrigger) || Time.time < nextShot) return;
            nextShot = Time.time + ShotEvery;
            if (ammo <= 0) { Sfx.Me("reload", 0.4f, 1.5f); if (!saidEmpty) { saidEmpty = true; Plugin.Show("Empty! Point the pistol at the ground for 2 seconds"); } return; }
            ammo--;
            Vector3 from = pistol.transform.TransformPoint(new Vector3(0f, 0.055f, 0.34f)), dir = hand.forward;
            Bits.Buzz(left, 1f, 0.07f);
            Link.SendOwn("rebel", 2, -1, from, dir);
            Bullet(-1, from, dir, true);
        }

        // ---- bullets ----

        private sealed class Shot { internal GameObject Go; internal Vector3 From, Way; internal float Born, Far, Was; internal bool Hers, Mine; }
        private static readonly List<Shot> shots = new List<Shot>();
        private static readonly List<KeyValuePair<GameObject, float>> flashes = new List<KeyValuePair<GameObject, float>>();
        private static readonly RaycastHit[] rays = new RaycastHit[32];

        /// <summary>How far a bullet gets before something solid.</summary>
        private static float Wall(Vector3 from, Vector3 dir)
        {
            float far = BulletFar;
            int n = Physics.RaycastNonAlloc(from, dir, rays, BulletFar, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = rays[i].collider;
                if (rays[i].distance < far && !(c is CharacterController) && c.attachedRigidbody == null && c.GetComponentInParent<NetworkAssign>() == null) far = rays[i].distance;
            }
            return far;
        }

        private static void Bullet(int who, Vector3 from, Vector3 dir, bool mine)
        {
            if (shots.Count > 60 || dir.sqrMagnitude < 0.5f) return;
            dir.Normalize();
            var turn = Quaternion.LookRotation(dir);
            var s = new Shot { From = from, Way = dir, Born = Time.time, Hers = who >= 0, Mine = mine, Far = Wall(from, dir), Go = Thing("rk_bullet") };
            if (s.Go != null) s.Go.transform.SetPositionAndRotation(from, turn);
            shots.Add(s);
            var flash = Thing("rk_flash");
            if (flash != null) { flash.transform.SetPositionAndRotation(from, turn); flashes.Add(new KeyValuePair<GameObject, float>(flash, Time.time + 0.06f)); }
            Sfx.Play("gunshot", from, 1f, 14f, who < 0 ? 1.06f : 0.9f);
        }

        private static void Bullets(float dt)
        {
            for (int i = flashes.Count - 1; i >= 0; i--) if (Time.time > flashes[i].Value) { Away(flashes[i].Key); flashes.RemoveAt(i); }
            var pm = PlayerManager.instance;
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                var s = shots[i];
                float far = Mathf.Min((Time.time - s.Born) * (s.Hers ? HerBullet : MyBullet), s.Far);
                Vector3 a = s.From + s.Way * s.Was, b = s.From + s.Way * far;
                bool over = far >= s.Far;
                if (s.Hers && pm != null && pm.centerEyeAnchor != null && Frost.Line(a, b, pm.centerEyeAnchor.transform.position) < 0.45f && HurtMe("Captain Rusk shot you")) over = true;
                if (s.Mine && Struck(s, a, b)) over = true;
                s.Was = far;
                if (over)
                {
                    if (s.Far < BulletFar && far >= s.Far) Bits.AddBit("bspark", b, Vector3.up - s.Way, 0.3f, 0.15f, 0.02f, true);
                    Away(s.Go);
                    shots.RemoveAt(i);
                }
                else if (s.Go != null) s.Go.transform.position = b;
            }
        }

        private static bool Struck(Shot s, Vector3 a, Vector3 b)
        {
            if (!Fight) return false;
            One best = null;
            float near = 1e9f;
            foreach (var o in all) if (Touch(o, a, b, BulletWide + BodyWide, out float far) && far < near) { near = far; best = o; }
            if (best == null) return false;
            int part = 0;
            if (best.Id == 0 && best.Act != Stagger)     // the whole line counts: the buckles are on the front of her
                for (int i = 0; i < 3 && part == 0; i++)
                    if ((buckles >> i & 1) != 0 && best.Part.TryGetValue("567"[i], out var tr) && tr != null && Vector3.Cross(tr.position - s.From, s.Way).magnitude < BuckleWide && Vector3.Dot(Ahead(best.Syaw), s.Way) < 0f) part = i + 1;
            Hit(best, part, best.Id == 0 ? BulletBoss : MyBulletHurts, s.Way, a + (b - a).normalized * near);
            return true;
        }

        // ---- messages ----

        private static bool Ok(float f) => f > -100000f && f < 100000f;
        private static bool Ok(Vector3 v) => v.sqrMagnitude < 1e10f;

        /// <summary>True if the message was one of these.</summary>
        internal static bool Message(PunPlayer from, string what, object[] d)
        {
            if (what != "rebel") return false;
            if (d.Length < 3 || !(d[1] is int op) || all[0] == null) return true;
            bool host = from.IsMasterClient && !Games.Host;
            if (op == 0)
            {
                if (!host || d.Length < 5 || !(d[2] is int size) || !(d[3] is int s) || !(d[4] is int players) || !Map || size < 1 || size > 2) return true;
                if (phase > Off && s == seed || Time.time < quiet && s == seed) return true;       // the same one again
                Begin(size, s, Mathf.Clamp(players, 1, 30));
                placeMe = true;
            }
            else if (op == 1) { if (host && d.Length > 4 && d[2] is int now && d[3] is float age && d[4] is float[] f) State(now, age, f); }
            else if (op == 2) { if (d.Length > 4 && d[2] is int who && d[3] is Vector3 p && d[4] is Vector3 way && Ok(p) && Ok(way) && Fight && (who < 0 ? Link.Ready(from, "rebelshot", 0.1f) : host)) Bullet(who, p, way, false); }
            else if (op == 3) { if (Games.Host && d.Length > 5 && d[2] is int id && d[3] is int part && d[4] is float amount && d[5] is Vector3 to && Ok(to)) Damage(id, part, amount, to); }
            else if (op == 4) { if (host && d.Length > 3 && d[2] is int id && d[3] is Vector3 to && Ok(to) && id > 0 && id < Ids && all[id].There) Falls(all[id], to); }
            else if (op == 7) { if (host && Fight && d.Length > 4 && d[2] is int id && d[3] is float left && Ok(left) && id > 0 && id < Ids && all[id].There && !all[id].Dead && Heard(all[id], left)) Hurt(all[id], left); }
            else if (op == 5) { if (host && phase > Off && d[2] is int won) { if (won == 1) Won(); else Remove(); } }
            else if (op == 6) { if (host && d.Length > 4 && d[2] is int actor && d[3] is Vector3 at && d[4] is float time && Ok(at) && time > 0f && time < 5f) HeardAim(actor, at, time); }
            return true;
        }

        private static void State(int now, float age, float[] f)
        {
            if (phase == Off || phase == Over || now < Speech || now > Boss || !Ok(age) || f.Length % Each != 0) return;
            heard = Time.time;
            if (now != phase || Mathf.Abs(Time.time - phaseAt - age) > 0.4f) { phase = now; phaseAt = Time.time - age; }
            if (placeMe) { if (now == Speech && age < 8f) PlaceMe(); placeMe = false; }      // also while they gather: the age is below zero then
            for (int i = 0; i < f.Length; i += Each)
            {
                int id = (int)f[i], act = (int)f[i + 4];
                if (!Ok(f[i + 1]) || !Ok(f[i + 2]) || !Ok(f[i + 3]) || !Ok(f[i + 5])) continue;
                if (id == -1) { part01 = Mathf.Clamp01(f[i + 1]); buckles = (int)f[i + 2] & 7; shown = (int)f[i + 3]; continue; }
                if (id < 0 || id >= Ids || act < 0 || act > Fall) continue;
                var o = all[id];
                if (act == Fall) { if (o.There) Falls(o, Vector3.zero); continue; }
                if (o.Dead && Time.time - o.DeadAt < 1.5f) continue;                 // I saw it fall; the host hears it in a moment
                if (!o.There || o.Dead) Put(o, f[i + 1], f[i + 2], f[i + 3], act);
                top = Mathf.Max(top, id);
                o.Seen = Time.time;
                if (id > 0 && Heard(o, 1f - (f[i + 4] - act) / 0.9f)) { o.Left = Mathf.Clamp01(1f - (f[i + 4] - act) / 0.9f); o.HitAt = Time.time - 1f; }
                if (Gathering) continue;                 // the clock says where they are
                o.X = f[i + 1]; o.Z = f[i + 2]; o.Yaw = f[i + 3] % 360f;
                float at = Time.time - Mathf.Clamp(f[i + 5], 0f, 60f);
                if (act == o.Act && at < o.ActAt + 0.4f) continue;
                o.Act = act; o.ActAt = at; o.Judged = o.Sound = false;
                if (act == Lunge && id == 0) continue;                               // it began where the lane is
                o.FromX = o.X; o.FromZ = o.Z;
            }
        }
    }
}
