// The Wall Ripper: only in Shiganshina.
// 1. It walks up to the back wall from outside and tears it in two. It roars: every house flies away. Most heap up against the walls,
//    some pile up into ten towers of rubble in the town.
// 2. It stays outside and sends its own titans in through the hole (the Wallborn: cut their glowing nape). Kill enough of them.
// 3. Then it is angry: a roar that shakes the whole map, and it comes in. Now it can be beaten.
// It wears four slabs of the wall: both shoulders, chest and back. Blades bounce off them. Put ONE hook into a slab and the OTHER into a
// tower of rubble, and hold on: the slab is torn off and flies to the tower. Under it is a wound, and only wounds can be cut.
// health[0..3]: 1 = that slab is on. A wound stays open for a while, then it slams a new piece of the wall on it. At three quarters, half and
// a quarter of its health the quake comes again, all four slabs are back, and more Wallborn come in.
// Its attacks. A1: pieces of the wall, or rocks from the sky. A2: a stamp, or three rings that run over the ground. A3: its claws, or
// fire from its chest. A4: it leaps to one of the bridges of the map, tears it out, jumps and throws it down (when all three are gone:
// a keep out of the ground), or it runs you down. A5: it slams its hands down, and spikes of rock
// shoot out of the ground. A6: the quake. Which of the two it is: by the number of the act, so everyone sees the same.
// The same as beasts3.inc of the Quest version.
using System.Collections.Generic;
using AoQShared;
using Photon.Pun;
using UnityEngine;
using PunPlayer = Photon.Realtime.Player;
using static DoggoLeveling.Bits;

namespace DoggoLeveling
{
    internal static partial class Beasts
    {
        // It walks up to the wall from outside; the wall starts to move; it is open; it roars through the hole, and the houses fly.
        private const float RipWalk = 4f, RipTear = 7f, RipOpen = 11f, RipIn = 14.5f, RipOut = -500f;
        private const float RipHold = 2.2f, RipWound = 18f;      // how long the two hooks have to stay where they are; how long a wound stays open
        private const int Horde = 12;
        private const string WbGroups = "bhlurv1324";
        private static readonly string[] SlabNames = { "right shoulder", "left shoulder", "chest", "back" };
        private static readonly System.Reflection.FieldInfo fHookL = Safe.Field(typeof(GrapplingHook), "leftHook"), fHookR = Safe.Field(typeof(GrapplingHook), "rightHook");
        /// <summary>What the host knows about one of its titans. Type 1 = a brute. State 1 = it strikes.</summary>
        private sealed class Wb { internal int Id, Type, Hp, State; internal float X, Z, Yaw, Next, Until; }
        private sealed class WbView
        {
            internal int Id, Type, Hp;
            internal float X, Z, Yaw, Sx, Sz, Syaw, Walk, Seen, Strike = -99f, Cut = -99f, Step;
            internal GameObject Go;
            internal readonly Dictionary<char, Transform> Part = new Dictionary<char, Transform>();
        }
        private static readonly List<Wb> wb = new List<Wb>();
        private static readonly List<WbView> wv = new List<WbView>();
        private static readonly float[] ripBack = new float[4];
        private static int ripLatch = -1, ripTower = -1, ripRegrown, ripStage, ripKills, ripNeed = 8, ripNextId = 1, ripBorn;
        private static float ripHold, ripNextSpawn, ripSaid, ripNextSend, ripNextThrow, ripGrowl, ripStrain;
        private static GameObject ripProp;
        private static Vector3 ripWas, ripFrom, ripEnd, ripStand, ripFlung;
        private static int ripPick = -1, ripPlanned = -1;
        private static bool Alt => (seq & 1) != 0;

        /// <summary>Where it stands when it is through the wall.</summary>
        internal static readonly Vector3 RipperHome = new Vector3(0f, 0f, -395f);

        private static int SlabsOn { get { int n = 0; for (int i = 0; i < 4; i++) if (health[i] > 0) n++; return n; } }
        private static float WbSize(int id, int type) => type != 0 ? 6.6f + id * 53 % 8 * 0.1f : 4.6f + id * 37 % 10 * 0.1f;

        private static string RipperStatus()
        {
            int p = (int)(health[Core] * 100L / Mathf.Max(1, Most(Core))), slabs = SlabsOn;
            if (act == Arrive) return "Wall Ripper: it is tearing the back wall apart!";
            if (ripStage < 2) return $"Wall Ripper: it waits outside and sends its titans in. Cut their glowing napes: {Mathf.Min(ripKills, ripNeed)} of {ripNeed}";
            if (slabs == 4) return $"Wall Ripper: {p}% left. One hook into a slab on it, the other into a tower of rubble, and hold on: the slab tears off";
            return $"Wall Ripper: {p}% left. {4 - slabs} wound{(slabs == 3 ? " is" : "s are")} open: cut {(slabs == 3 ? "it" : "them")}! {slabs} slab{(slabs == 1 ? " is" : "s are")} still on it";
        }

        private static void RipperGone()
        {
            foreach (var v in wv) if (v.Go != null) Object.Destroy(v.Go);
            wv.Clear();
            wb.Clear();
            if (ripProp != null) Object.Destroy(ripProp);
            ripProp = null;
        }

        private static void RipperStart()
        {
            RipperGone();
            ripLatch = ripTower = -1; ripHold = 0f; ripRegrown = ripStage = ripKills = 0; ripNeed = 8; ripNextSpawn = ripNextThrow = 0f;
            for (int i = 0; i < 4; i++) ripBack[i] = 0f;
        }

        // ---- the Wallborn: its own titans ----

        /// <summary>Host: one more comes in through the hole.</summary>
        private static void HordeSpawn()
        {
            if (wb.Count >= Horde) return;
            int id = ripNextId++;
            if (ripNextId > 90000) ripNextId = 1;
            int type = ripBorn++ % 4 == 3 ? 1 : 0;
            wb.Add(new Wb { Id = id, Type = type, Hp = type != 0 ? 2400 : 600, X = Random.Range(-26f, 26f), Z = -456f, Next = Time.time + 2f });
        }

        /// <summary>Everyone: this one strikes at that place.</summary>
        private static void HordeStrike(int id, Vector3 p)
        {
            foreach (var v in wv)
            {
                if (v.Id != id) continue;
                v.Strike = Time.time;
                Place(null, p, Time.time + 1.1f, 0.35f, v.Type != 0 ? 11f : 8f, 3f * WbSize(id, v.Type) + 4f, Vector3.one, "bmark");
                Sfx.Play("hordegrowl", new Vector3(v.Sx, home.y + 2.5f * WbSize(id, v.Type), v.Sz), 1f, 60f, v.Type != 0 ? 0.8f : 1.1f);
            }
        }

        private static void HordeTake(float[] f)
        {
            int n = f.Length;
            foreach (var v in wv)
            {
                bool found = false;
                for (int k = 0; k < n; k += 6) if ((int)f[k] == v.Id) found = true;
                if (!found) v.Hp = 0;                    // it is not on the list any more: someone cut it down
            }
            for (int k = 0; k + 5 < n; k += 6)
            {
                if (float.IsNaN(f[k + 2]) || float.IsInfinity(f[k + 2]) || float.IsNaN(f[k + 3]) || float.IsInfinity(f[k + 3]) || float.IsNaN(f[k + 4]) || float.IsInfinity(f[k + 4]) || f[k] < 1f) continue;
                WbView v = null;
                foreach (var o in wv) if (o.Id == (int)f[k]) v = o;
                if (v == null)
                {
                    if (wv.Count >= Horde) continue;
                    v = new WbView { Id = (int)f[k], Sx = f[k + 2], Sz = f[k + 3], Syaw = f[k + 4] };
                    wv.Add(v);
                }
                v.Type = f[k + 1] > 0.5f ? 1 : 0; v.X = f[k + 2]; v.Z = f[k + 3]; v.Yaw = f[k + 4]; v.Hp = (int)f[k + 5]; v.Seen = Time.time;
            }
        }

        private static void HordeSend()
        {
            var f = new float[wb.Count * 6];
            int n = 0;
            foreach (var h in wb) { f[n++] = h.Id; f[n++] = h.Type; f[n++] = h.X; f[n++] = h.Z; f[n++] = h.Yaw; f[n++] = h.Hp; }
            ripNextSend = Time.time + 0.2f;
            Link.SendFast(new object[] { "beastrip", ripStage, ripKills, ripNeed, f });
            HordeTake(f);
        }

        private static int RipPlayers()
        {
            int n = 0;
            if (PhotonNetwork.CurrentRoom == null) return 1;
            foreach (var kv in Games.Places())
            {
                var who = PhotonNetwork.CurrentRoom.GetPlayer(kv.Key);
                if (who != null && Frost.Sees(who) && !Gym.Contains(kv.Value)) n++;
            }
            return n;
        }

        /// <summary>Host: they walk to the players and strike.</summary>
        private static void HordeHost(float dt)
        {
            float now = Time.time;
            int players = RipPlayers();
            var places = PhotonNetwork.CurrentRoom != null ? Games.Places() : null;
            for (int i = 0; i < wb.Count; i++)
            {
                var h = wb[i];
                float size = WbSize(h.Id, h.Type), near = 1e9f, reach = h.Type != 0 ? 13f : 9f;
                Vector3 T = new Vector3(0f, home.y, -300f);
                bool has = false;
                if (places != null)
                    foreach (var kv in places)
                    {
                        var who = PhotonNetwork.CurrentRoom.GetPlayer(kv.Key);
                        float dx = kv.Value.x - h.X, dz = kv.Value.z - h.Z, far = Mathf.Sqrt(dx * dx + dz * dz);
                        if (who == null || !Frost.Sees(who) || Gym.Contains(kv.Value) || far > near) continue;
                        near = far; T = kv.Value; has = true;
                    }
                if (h.State == 1) { if (now > h.Until) h.State = 0; continue; }
                Vector3 to = T;
                if (h.Z < -428f) to = new Vector3(h.X, 0f, -420f);     // first through the hole
                float d = Mathf.Sqrt((to.x - h.X) * (to.x - h.X) + (to.z - h.Z) * (to.z - h.Z)), speed = (h.Type != 0 ? 6.5f : 9.5f) * (ripStage == 2 ? 1.15f : 1f);
                if (d > 1f) h.Yaw += Mathf.Clamp(Mathf.DeltaAngle(h.Yaw, YawOf(new Vector3(to.x - h.X, 0f, to.z - h.Z))), -150f * dt, 150f * dt);
                if (has && h.Z >= -428f && d < reach && T.y < home.y + 3f * size + 8f && now > h.Next)
                {
                    var p = new Vector3(T.x, home.y, T.z);
                    h.State = 1; h.Until = now + 2f; h.Next = now + 3.4f;
                    Link.SendOwn("beastwb", h.Id, p);
                    HordeStrike(h.Id, p);
                }
                else if (d > reach * 0.6f) { h.X += Mathf.Sin(h.Yaw * Mathf.Deg2Rad) * speed * dt; h.Z += Mathf.Cos(h.Yaw * Mathf.Deg2Rad) * speed * dt; }
                for (int k = 0; k < wb.Count; k++)       // not through each other
                {
                    var o = wb[k];
                    float gap = Mathf.Sqrt((o.X - h.X) * (o.X - h.X) + (o.Z - h.Z) * (o.Z - h.Z)), want = size * 0.9f + WbSize(o.Id, o.Type) * 0.9f;
                    if (k == i || gap > want || gap < 0.01f) continue;
                    h.X += (h.X - o.X) / gap * (want - gap) * 0.5f; h.Z += (h.Z - o.Z) / gap * (want - gap) * 0.5f;
                }
                h.X = Mathf.Clamp(h.X, h.Z < -430f ? -30f : -380f, h.Z < -430f ? 30f : 380f);
                h.Z = Mathf.Clamp(h.Z, -458f, 400f);
            }
            int cap = ripStage < 2 ? Mathf.Min(7, 3 + players) : 2 + ripRegrown;
            if (ripStage >= 1 && now > ripNextSpawn && wb.Count < cap) { ripNextSpawn = now + (ripStage < 2 ? 2.2f : 9f); HordeSpawn(); }
            if (now > ripNextSend) HordeSend();
        }

        private static Vector3 WbNape(WbView v) { float s = WbSize(v.Id, v.Type); return new Vector3(v.Sx, home.y, v.Sz) + Quaternion.Euler(0f, v.Syaw, 0f) * new Vector3(0f, 2.3f * s, -0.28f * s); }
        private static void WbTurn(WbView v, char g, float x, float y, float z) { if (v.Part.TryGetValue(g, out var t) && t != null) t.localRotation = Quaternion.Euler(x, y, z); }

        /// <summary>Everyone, every frame: how they look and move.</summary>
        private static void HordeTick(float dt)
        {
            float now = Time.time;
            for (int i = wv.Count - 1; i >= 0; i--)
            {
                var v = wv[i];
                float size = WbSize(v.Id, v.Type), tall = 3f * size;
                var feet = new Vector3(v.Sx, home.y, v.Sz);
                if (v.Hp <= 0 || now - v.Seen > 1.2f)    // it falls apart
                {
                    for (int k = 0; k < 9; k++) AddBit(k % 3 != 0 ? "brock" : "lump", Up(feet, Random.Range(0.2f, 1f) * tall), Up(Random.insideUnitSphere * 14f, 8f), 2.2f, size * Random.Range(0.35f, 0.7f), 0.02f, true);
                    for (int k = 0; k < 4; k++) Dust(Up(feet, k * tall * 0.3f), size * 2.4f);
                    Burst("bspark", WbNape(v), 8, 12f, 1.5f);
                    Sfx.Play("hordedie", Up(feet, tall * 0.7f), 1f, 90f, v.Type != 0 ? 0.8f : 1.1f);
                    if (v.Go != null) Object.Destroy(v.Go);
                    wv.RemoveAt(i);
                    continue;
                }
                if (v.Go == null)
                {
                    v.Part.Clear();
                    v.Go = Build(v.Type != 0 ? "wallbrute" : "wallborn", WbGroups, v.Part);
                    if (v.Go == null) continue;
                }
                float bx = v.Sx, bz = v.Sz, k2 = 1f - Mathf.Exp(-8f * dt);
                v.Sx += (v.X - v.Sx) * k2; v.Sz += (v.Z - v.Sz) * k2; v.Syaw += Mathf.DeltaAngle(v.Syaw, v.Yaw) * k2;
                float speed = Mathf.Sqrt((v.Sx - bx) * (v.Sx - bx) + (v.Sz - bz) * (v.Sz - bz)) / Mathf.Max(dt, 0.001f), going = Mathf.Clamp01(speed / 4f), before = Mathf.Sin(v.Walk);
                v.Walk += dt * (3.2f + speed * 0.22f) * going;
                float s = Mathf.Sin(v.Walk), c = Mathf.Cos(v.Walk), since = now - v.Strike, hit = now - v.Cut < 0.15f ? 1.06f : 1f;
                float up = since < 0.9f ? Sm(since / 0.7f) : since < 1.3f ? 1f - Sm((since - 1f) / 0.14f) : 0f, down = since > 1f && since < 2f ? Sm((since - 1f) / 0.14f) * (1f - Sm((since - 1.5f) / 0.5f)) : 0f;
                float sway = Mathf.Sin(Mathf.Repeat(now, 1000f) * 1.3f + v.Id);
                feet = new Vector3(v.Sx, home.y + Mathf.Abs(s) * 0.05f * size * going, v.Sz);
                v.Go.transform.localScale = Vector3.one * (size * hit);
                v.Go.transform.SetPositionAndRotation(feet, Quaternion.Euler(7f * going + 24f * down - 8f * up, v.Syaw, 3f * s * going));
                WbTurn(v, '1', -34f * s * going, 0f, 0f);
                WbTurn(v, '2', 34f * s * going, 0f, 0f);
                WbTurn(v, '3', Mathf.Max(0f, 46f * c) * going + 4f, 0f, 0f);
                WbTurn(v, '4', Mathf.Max(0f, -46f * c) * going + 4f, 0f, 0f);
                WbTurn(v, 'l', 26f * s * going - 165f * up + 30f * down, 0f, 6f + 3f * sway);
                WbTurn(v, 'r', -26f * s * going - 165f * up + 30f * down, 0f, -6f - 3f * sway);
                WbTurn(v, 'u', -16f - 12f * going - 20f * up, 0f, 0f);
                WbTurn(v, 'v', -16f - 12f * going - 20f * up, 0f, 0f);
                WbTurn(v, 'h', -10f * up + 16f * down + 3f * sway, 12f * sway * (1f - up), 0f);
                if (going > 0.3f && s * before < 0f && now > v.Step) { v.Step = now + 0.3f; Sfx.Play("ripstep", feet, 0.55f, 40f, v.Type != 0 ? 1.5f : 1.9f); Dust(feet, size * 1.2f); }
                if (Random.Range(0, 500) == 0) Sfx.Play("hordegrowl", Up(feet, tall * 0.8f), 0.8f, 50f, v.Type != 0 ? 0.75f : 1f);
                if (Random.Range(0, 6) == 0) AddBit("bspark", WbNape(v) + Random.insideUnitSphere * (size * 0.12f), new Vector3(0f, 2f, 0f), 0.6f, 0.12f * size, 0.02f, false);
            }
        }

        private static void RipperMessage(PunPlayer from, string what, object[] d)
        {
            if (!from.IsMasterClient || Games.Host) return;
            if (what == "beastrip")
            {
                if (d.Length < 5 || !(d[1] is int stage) || !(d[2] is int kills) || !(d[3] is int need) || !(d[4] is float[] f) || f.Length % 6 != 0 || f.Length > Horde * 6) return;
                ripStage = stage; ripKills = kills; ripNeed = need;
                HordeTake(f);
            }
            else if (d.Length > 2 && d[1] is int id && d[2] is Vector3 p && !float.IsNaN(p.x) && !float.IsNaN(p.z) && p.magnitude < 5000f) HordeStrike(id, p);
        }

        // ---- cutting it, and tearing its slabs off ----

        private static bool RipperHit(Vector3 p, float reach, int amount)
        {
            foreach (var v in wv)                        // its titans first
            {
                if (v.Hp <= 0) continue;
                float size = WbSize(v.Id, v.Type);
                if (Vector3.Distance(p, WbNape(v)) < 1f + size * 0.24f + reach)
                {
                    if (Time.time - v.Cut < 0.3f) return false;
                    v.Cut = Time.time;
                    Plugin.Show("Nape hit! " + amount);
                    Burst("bspark", p, 6, 9f, 1.2f);
                    Sfx.Play("tink", p, 1f, 30f, Random.Range(0.7f, 0.9f));
                    SayHit(400 + v.Id, amount);
                    return true;
                }
                if (Flat(p, new Vector3(v.Sx, 0f, v.Sz)) < size * 0.8f + reach && p.y < home.y + 3f * size) { Word("Its titans are rock. Only the glowing nape, at the back of the neck, can be cut"); return false; }
            }
            for (int k = 0; k < 4; k++)
            {
                if (Vector3.Distance(p, SpotAt(k)) > (health[k] > 0 ? 9.5f : 7.5f) + reach) continue;       // the slab is bigger than the wound under it
                if (health[k] > 0) { Word(ripStage < 2 ? "Your blade bounces off the stone! First cut down its titans" : "Your blade bounces off the stone! One hook into this slab and the other into a tower of rubble, and hold on"); return false; }
                Plugin.Show("Wound hit! " + amount);
                Burst("bspark", p, 5, 9f, 1.4f);
                Sfx.Play("tink", p, 1f, 30f, Random.Range(0.6f, 0.8f));
                SayHit(k, amount);
                return true;
            }
            if (Flat(p, shown) < K.Wide + reach && p.y < shown.y + K.Top)
                Word(ripStage < 2 ? "Nothing cuts it yet. Cut down its titans first" : SlabsOn == 4 ? "Nothing cuts it. Tear a slab of wall off it first: one hook into the slab, the other into a tower of rubble" : "Only its open wounds can be cut");
            return false;
        }

        private static void RipperHeard(int what, int amount, int by)
        {
            if (what >= 400)                             // someone cut one of its titans
            {
                for (int i = 0; i < wb.Count; i++)
                {
                    var h = wb[i];
                    if (h.Id != what - 400) continue;
                    h.Hp -= amount;
                    if (h.Hp > 0) { HordeSend(); return; }
                    wb.RemoveAt(i);
                    ripKills++;
                    HordeSend();
                    if (ripStage < 2 && ripKills < ripNeed && (ripNeed - ripKills) % 2 == 0) Link.Announce($"{Games.Name(by)} cut one down! {ripNeed - ripKills} more, and the Wall Ripper comes in");
                    return;
                }
                return;
            }
            if (what >= 300 && what < 400)               // someone tore a slab off: which one, and to which tower
            {
                int k = (what - 300) % 10, tower = (what - 300) / 10;
                if (k > 3 || health[k] <= 0 || act == Arrive || ripStage < 2) return;
                health[k] = 0;
                ripBack[k] = Time.time + RipWound;
                Link.Announce($"{Games.Name(by)} tore the slab off its {SlabNames[k]}! Cut the wound under it, before it covers it again");
                Begin(HurtAct, Rip.TowerTop(tower));
                nextAttack = Time.time + Length[kind][HurtAct] + 0.5f;
                return;
            }
            if (what >= 0 && what < 4 && health[what] <= 0 && ripStage == 2) Damage(Core, amount, by);
        }

        /// <summary>Once for each A4, on every machine: where the run ends, or which bridge it takes and where it stands to take it.</summary>
        private static void RipPlan(Vector3 start)
        {
            if (act != A4 || ripPlanned == seq) return;
            ripPlanned = seq;
            ripFrom = new Vector3(start.x, gy, start.z);
            Vector3 way = new Vector3(aim.x - start.x, 0f, aim.z - start.z);
            way = way.magnitude > 1f ? way.normalized : Ahead(facing);
            ripEnd = new Vector3(Mathf.Clamp(aim.x + way.x * 50f, -300f, 300f), gy, Mathf.Clamp(aim.z + way.z * 50f, -395f, 380f));
            ripPick = Alt ? -1 : Rip.BridgeNear(start);
            if (ripPick >= 0)
            {
                Vector3 b = Rip.BridgeAt(ripPick), off = new Vector3(start.x - b.x, 0f, start.z - b.z);
                off = off.magnitude > 1f ? off.normalized : Vector3.right;
                ripStand = new Vector3(b.x + off.x * 34f, gy, b.z + off.z * 34f);
            }
        }

        /// <summary>Everyone: what it threw comes down. Pieces fly everywhere, and a ring runs out.</summary>
        private static void BigLanding()
        {
            float now = Time.time;
            Sfx.Play("crash", aim, 1f, 1200f, 0.7f); Sfx.Play("blast", aim, 1f, 900f, 0.6f);
            ShakeHands(1f, 1f);
            QuakeWave(aim, 30, 70f, 16f);
            Burst("lump", Up(aim, 6f), 14, 40f, 6f); Burst("brock", Up(aim, 6f), 24, 50f, 5f);
            Hazard(Ring, null, aim, aim, now, now, now + 2.5f, 40f, 4f, Vector3.one, null, 0);
            for (int i = 0; i < 16; i++)
            {
                float w = i * 22.5f + Rr() * 15f, far = 85f + Rr() * 80f;
                Vector3 b = aim + Ahead(w) * far;
                b.y = FloorAt(b, aim.y);
                float takes = 1.5f + Rr() * 0.7f;
                Hazard(Shot, i % 3 != 0 ? "lump" : "brock", Up(aim, 8f), b, now, now + takes, 0f, 10f, 45f, Vector3.one * 7f, "bmark", 0);
            }
        }

        // ---- host: what it does ----

        private static int RipperLead(float dt, Vector3 T, bool has, float d, float speed, ref Vector3 goal)
        {
            float now = Time.time, t = now - actAt, r = Random.value;
            int a = act;
            HordeHost(dt);
            if (a == Arrive)
            {
                pos = new Vector3(0f, home.y, t < RipWalk ? Mathf.Lerp(-560f, RipOut, t / RipWalk) : RipOut);
                yaw = 0f;
                return -1;
            }
            pos.y = gy;
            if (ripStage == 0)                           // the wall is open: its titans come
            {
                ripStage = 1;
                ripNeed = Mathf.Clamp(6 + 2 * RipPlayers(), 8, 16);
                ripNextSpawn = now;
                ripNextThrow = now + 9f;
                Link.Announce("The Wall Ripper waits outside, and its titans come in through the hole! Cut their glowing napes");
            }
            if (ripStage == 1)
            {
                pos = new Vector3(0f, gy, RipOut);
                yaw = 0f;
                if (a >= 0) return -1;
                if (ripKills >= ripNeed)                 // enough: now it is angry
                {
                    ripStage = 2;
                    ripNextSpawn = now + 14f;
                    HordeSend();
                    Link.Announce("The Wall Ripper is ANGRY! The whole town shakes, and it comes in. Tear its slabs off: one hook in a slab, the other in a tower of rubble");
                    goal = pos;
                    return A6;
                }
                if (has && now > ripNextThrow) { ripNextThrow = now + 9f; goal = new Vector3(T.x, FloorAt(T, T.y - 1.6f), T.z); return A1; }       // where they stand: on the ground, a roof or the wall
                return -1;
            }
            if (a < 0 && has && d > 6f) yaw = YawOf(T - pos);
            for (int k = 0; k < 4; k++)
                if (health[k] <= 0 && now > ripBack[k])            // it slams a new piece of the wall on the wound
                {
                    health[k] = 1;
                    SendState(true);
                    Link.Announce($"The Wall Ripper covers its {SlabNames[k]} again");
                }
            int left = (int)(health[Core] * 4L / Mathf.Max(1, Most(Core))), step = left >= 3 ? 0 : 3 - left;      // 1, 2, 3: under three quarters, half, a quarter
            if (step > ripRegrown && health[Core] > 0 && (a < 0 || a == HurtAct))        // the quake again: it tears new stone out of the wall
            {
                ripRegrown = step;
                for (int k = 0; k < 4; k++) health[k] = 1;
                for (int k = 0; k < 2 + step; k++) HordeSpawn();
                Link.Announce(step == 3 ? "The Wall Ripper is nearly beaten: it is faster now, and all its slabs are back!" : "The Wall Ripper tears new slabs out of the wall, and more of its titans come in!");
                goal = pos;
                return A6;
            }
            if (a == A4)
            {
                RipPlan(pos);
                if (Alt)                                 // the run
                {
                    pos = Vector3.Lerp(ripFrom, ripEnd, Mathf.Clamp01((t - 1.5f) / 2.6f));
                    yaw = YawOf(ripEnd - ripFrom);
                    if (t > 5.2f) { lastAct = A4; act = -1; nextAttack = now + 1.2f; SendState(true); }
                }
                else if (ripPick >= 0)                   // the leap to the bridge; then it turns to where it throws
                {
                    pos = Vector3.Lerp(ripFrom, ripStand, Sm(t / 1.4f));
                    yaw = t < 2.6f ? YawOf(Rip.BridgeAt(ripPick) - pos) : YawOf(aim - pos);
                }
                return -1;
            }
            if (a >= 0) return -1;
            if (pos.z < -398f) { WalkTo(new Vector3(0f, gy, -390f), 17f, dt); yaw = 0f; return -1; }       // through the hole first
            float wait = ripRegrown >= 2 ? 0.5f : 1.2f;
            if (nextAttack > now + wait) nextAttack = now + wait;
            if (!(has && now > nextAttack))
            {
                if (has && d > 55f) { WalkTo(T, 10f * speed, dt); pos.x = Mathf.Clamp(pos.x, -300f, 300f); pos.z = Mathf.Clamp(pos.z, -395f, 380f); }
                return -1;
            }
            goal = new Vector3(T.x, FloorAt(T, T.y - 1.6f), T.z);       // where they stand: on the ground, a roof or the wall
            if (lastAct != A4 && d > 60f && r < 0.3f) return A4;
            if (lastAct != A5 && d > 30f && r < 0.45f) return A5;
            if (d < 70f) return lastAct != A2 && r < 0.72f ? A2 : A3;
            if (d < 120f) return lastAct != A3 && r < 0.75f ? A3 : A1;
            return lastAct != A1 ? A1 : A5;
        }

        // ---- everyone: what its acts look and sound like ----

        private static void QuakeWave(Vector3 p, int n, float speed, float size) { for (int i = 0; i < n; i++) AddBit("bdust", Up(p, 2f), Ahead(i * 360f / n) * speed, 2.2f, size, size * 1.6f, false); }
        private static void ShakeHands(float much, float time) { Bits.Buzz(true, much, time); Bits.Buzz(false, much, time); }

        private static void RipperActs()
        {
            float now = Time.time, t = now - actAt;
            bool have = MyHead(out var head);
            Vector3 gap = new Vector3(0f, home.y, -447f), chest = Up(shown, K.Middle), feet = new Vector3(shown.x, gy, shown.z), mouth = Up(shown, K.Top * 0.9f) + Ahead(facing) * 12f;
            if (act != A4 && ripProp != null) { Object.Destroy(ripProp); ripProp = null; }
            RipPlan(shown);
            if (act != Arrive && Flat(shown, ripWas) > 0.12f && now > nextStep)       // its steps
            {
                float near = have ? Mathf.Clamp01(1f - Flat(head, shown) / 400f) : 0f;
                nextStep = now + 0.85f;
                Sfx.Play("ripstep", feet, 1f, 500f, 0.8f);
                Dust(feet, 34f);
                QuakeWave(feet, 10, 26f, 8f);
                ShakeHands(0.3f + 0.5f * near, 0.2f);
            }
            ripWas = shown;
            if (act < 0 && now > ripGrowl) { ripGrowl = now + Random.Range(6f, 11f); Sfx.Play("ripgrowl", mouth, 1f, 500f, Random.Range(0.9f, 1.1f)); }
            if (act == Arrive)
            {
                if (Cue(0, 0f)) Sfx.Play("quake", gap, 1f, 600f, 0.8f);
                if (t < RipWalk && now > nextStep)
                {
                    nextStep = now + 1.05f;
                    Sfx.Play("ripstep", gap, 1f, 600f, 0.7f);
                    ShakeHands(0.5f, 0.15f);
                    for (int i = 0; i < 6; i++) Dust(new Vector3(Random.Range(-60f, 60f), home.y + Random.Range(0f, 80f), -446f), 10f);
                }
                if (Cue(1, RipWalk)) { Sfx.Play("slam", gap, 1f, 600f, 0.5f); Sfx.Play("tear", gap, 1f, 700f, 1f); for (int i = 0; i < 10; i++) Dust(new Vector3(Random.Range(-8f, 8f), home.y + i * 9f, -446f), 14f); }
                if (t > RipWalk && t < RipTear && now > nextDust)
                {
                    nextDust = now + 0.22f;
                    var p = new Vector3(Random.Range(-6f, 6f), home.y + Random.Range(0f, 90f), -446f);
                    Dust(p, 12f);
                    Burst("brock", p, 3, 14f, 2.5f);
                    Sfx.Play("break", p, 0.8f, 400f, Random.Range(0.4f, 0.7f));
                }
                if (Cue(2, RipTear)) { Sfx.Play("riproar", gap, 1f, 800f, 1.1f); Sfx.Play("tear", gap, 1f, 800f, 0.8f); ShakeHands(1f, 0.6f); }
                if (Cue(4, RipTear + 2.4f)) Sfx.Play("tear", gap, 1f, 800f, 0.7f);
                if (t > RipTear && t < RipOpen + 0.5f && now > nextDust)       // stones fall out of the tear
                {
                    float wide = 13f + 38f * Sm((t - RipTear) / (RipOpen - RipTear));
                    nextDust = now + 0.1f;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        var p = new Vector3(s * wide, home.y + Random.Range(5f, 88f), Random.Range(-462f, -448f));
                        AddBit(Random.value < 0.5f ? "brock" : "lump", p, new Vector3(-s * Random.Range(2f, 10f), Random.Range(-2f, 6f), Random.Range(2f, 14f)), 3f, Random.Range(2.5f, 6f), 0.02f, true);
                        Dust(p, 13f);
                    }
                    if (Random.value < 0.3f) Sfx.Play("rumble", gap, 0.9f, 500f, Random.Range(0.5f, 0.9f));
                }
                if (Cue(5, RipOpen)) { Sfx.Play("crash", gap, 1f, 800f, 0.8f); ShakeHands(1f, 0.5f); if (Games.Host) Link.Announce("The houses are about to fly, and they kill! Get up on the wall, or high above the roofs"); }
                if (Cue(3, RipIn))                       // the roar that throws the houses
                {
                    Sfx.Play("riproar", Up(gap, 60f), 1f, 1000f, 0.9f);
                    ShakeHands(1f, 1.2f);
                    QuakeWave(gap, 30, 70f, 14f);
                    Night.Begin();
                    if (Games.Host) Link.Announce("The Wall Ripper roars through the hole, and every house flies away! Some pile up into towers of rubble");
                }
                return;
            }
            if (act == HurtAct)                          // a slab was torn off: it is pulled towards the tower
            {
                if (Cue(0, 0f)) { Sfx.Play("riproar", mouth, 0.9f, 500f, 1.5f); Burst("brock", chest, 18, 22f, 4f); ShakeHands(0.8f, 0.4f); }
                if (Cue(1, 0.8f) && Vector3.Distance(aim, shown) < 600f) { Burst("brock", aim, 20, 26f, 4f); Burst("lump", aim, 6, 18f, 3f); Dust(aim, 44f); Sfx.Play("crash", aim, 0.9f, 400f, 1.4f); }
            }
            else if (act == Roar)
            {
                if (Cue(0, 0.6f)) { Sfx.Play("riproar", mouth, 1f, 700f, 1f); ShakeHands(1f, 0.8f); QuakeWave(feet, 16, 45f, 12f); }
            }
            else if (act == A6)                          // the quake: the whole town shakes, and everything that was thrown hops
            {
                if (Cue(0, 0.4f)) { Sfx.Play("riproar", mouth, 1f, 1200f, 0.85f); QuakeWave(feet, 24, 60f, 14f); }
                if (Cue(1, 1f)) { Rip.Shake(); Sfx.Me("quake", 1f); Sfx.Play("crash", feet, 1f, 900f, 0.6f); ShakeHands(1f, 3f); QuakeWave(feet, 30, 90f, 16f); }
                if (Cue(2, 2.6f)) { Sfx.Play("riproar", mouth, 1f, 1200f, 1.1f); for (int i = 0; i < 4; i++) if (health[i] > 0) Burst("brock", SpotAt(i), 10, 14f, 3f); }
                if (t > 1f && t < 4.2f && now > nextDust)        // dust and stones come down everywhere
                {
                    nextDust = now + 0.08f;
                    Vector3 me = have ? head : feet, p = new Vector3(me.x + Random.Range(-60f, 60f), me.y + Random.Range(20f, 60f), me.z + Random.Range(-60f, 60f));
                    AddBit(Random.Range(0, 5) < 3 ? "brock" : "bdust", p, new Vector3(Random.Range(-2f, 2f), -18f, Random.Range(-2f, 2f)), 2.5f, Random.Range(0.6f, 2.2f), 0.02f, true);
                    AddBit("brock", Rip.TowerTop(Random.Range(0, Rip.Towers)) + Random.insideUnitSphere * 12f, new Vector3(Random.Range(-6f, 6f), -4f, Random.Range(-6f, 6f)), 3f, Random.Range(1.5f, 3.5f), 0.02f, true);
                    if (Random.Range(0, 3) == 0) Dust(new Vector3(me.x + Random.Range(-90f, 90f), gy + 1f, me.z + Random.Range(-90f, 90f)), 12f);
                }
            }
            else if (act == A1 && !Alt)                  // it throws houses: they land where you stand, on the ground, on a roof or on the wall
            {
                if (!Cue(0, 0.7f)) return;
                Sfx.Play("slabrip", chest, 1f, 400f, 1.2f);
                for (int i = 0; i < 9 + ripRegrown * 3; i++)
                {
                    float w = Rr() * 2f * Mathf.PI, far = i > 0 ? 12f + Rr() * 34f : 0f;
                    var b = new Vector3(aim.x + Mathf.Sin(w) * far, aim.y, aim.z + Mathf.Cos(w) * far);
                    b.y = FloorAt(b, aim.y);
                    Hazard(Shot, "flyhouse", Up(shown, 62f), b, now + i * 0.16f, now + 2.6f + i * 0.16f, 0f, 10f, 60f, Vector3.one * 11f, "bmark", 0);
                }
            }
            else if (act == A1)                          // it roars at the sky, and rocks come down
            {
                if (Cue(0, 0.3f)) { Sfx.Play("riproar", mouth, 1f, 700f, 1.3f); QuakeWave(feet, 12, 40f, 10f); }
                if (Cue(1, 0.9f))
                    for (int i = 0; i < 12 + ripRegrown * 2; i++)
                    {
                        float w = Rr() * 2f * Mathf.PI, far = i < 2 ? 0f : 14f + Rr() * 60f;
                        var b = new Vector3(aim.x + Mathf.Sin(w) * far, aim.y, aim.z + Mathf.Cos(w) * far);
                        float ox = Rr() * 40f - 20f, oz = Rr() * 40f - 20f;
                        var top = new Vector3(b.x + ox, b.y + 240f, b.z + oz);
                        b.y = FloorAt(b, aim.y);
                        Hazard(Shot, "lump", top, b, now + i * 0.22f, now + 2f + i * 0.22f, 0f, 12f, 0f, Vector3.one * 8f, "bmark", 0);
                    }
            }
            else if (act == A2 && !Alt)                  // it stamps: be off the ground
            {
                if (Cue(0, 0f)) { Hazard(Zone, null, feet, shown, now, actAt + 1.7f, actAt + 2f, 75f, 9f, Vector3.one, "bmark", 0); Sfx.Play("rumble", shown, 1f, 300f, 0.6f); }
                if (Cue(1, 1.7f)) { Sfx.Play("crash", shown, 1f, 600f, 1.1f); ShakeHands(1f, 0.4f); QuakeWave(feet, 20, 50f, 12f); }
            }
            else if (act == A2)                          // both fists on the ground, three times: a ring runs out each time. Be above it
            {
                for (int i = 0; i < 3; i++)
                    if (Cue(i, 1.3f + i * 0.75f))
                    {
                        Hazard(Ring, null, feet, feet, now, now, now + 4f, 42f, 4f, Vector3.one, null, 0);
                        for (int k = 0; k < 28; k++) AddBit("bdust", Up(feet, 1f), Ahead(k * 360f / 28f) * 42f, 4f, 7f, 9f, false);
                        Sfx.Play("crash", feet, 1f, 600f, 1.2f + i * 0.15f);
                        ShakeHands(1f, 0.3f);
                    }
            }
            else if (act == A3 && !Alt)                  // its claws sweep over the ground in front of it
            {
                if (Cue(0, 0.2f))
                {
                    float mid = YawOf(aim - shown);
                    for (int i = 0; i < 9; i++)
                    {
                        Vector3 p = feet + Ahead(mid - 64f + i * 16f) * (50f + i % 2 * 22f);
                        p.y = aim.y;
                        Place(null, p, actAt + 1.5f + i * 0.07f, 0.3f, 15f, 34f, Vector3.one, "bmark");
                    }
                }
                if (Cue(1, 1.5f)) { Sfx.Play("slam", shown, 1f, 400f, 0.9f); Sfx.Play("throw", shown, 1f, 300f, 0.5f); Dust(shown + Ahead(facing) * 50f, 30f); }
            }
            else if (act == A3)                          // the fire in its chest: it sweeps over the ground from one side to the other
            {
                float mid = YawOf(aim - shown);
                if (Cue(0, 0.2f))
                {
                    Sfx.Play("flame", chest, 1f, 500f, 0.8f);
                    for (int i = 0; i < 11; i++)
                        for (int k = 0; k < 3; k++)
                            Place(null, new Vector3(0f, aim.y - feet.y, 0f) + feet + Ahead(mid - 55f + i * 11f) * (42f + k * 30f), actAt + 1.2f + i * 0.16f, 0.4f, 14f, 16f, Vector3.one, "bmark");
                }
                if (Cue(1, 1.9f)) Sfx.Play("flame", chest, 1f, 500f, 1f);
                if (t > 1.1f && t < 3.1f)
                {
                    float w = mid - 55f + Mathf.Clamp01((t - 1.2f) / 1.76f) * 110f;
                    for (int i = 0; i < 2; i++)
                    {
                        Vector3 to = feet + Ahead(w + Random.Range(-4f, 4f)) * Random.Range(40f, 105f);
                        AddBit(Random.Range(0, 3) != 0 ? "burst" : "fireball", chest, (to - chest) * 1.4f, 0.7f, Random.Range(3f, 6f), 9f, false);
                    }
                }
            }
            else if (act == A4 && Alt)                   // it runs you down: get out of its way, or very high up
            {
                float far = Flat(ripEnd, ripFrom);
                if (Cue(0, 0f))
                {
                    int n = Mathf.Min(13, (int)(far / 34f) + 1);
                    Sfx.Play("riproar", mouth, 1f, 900f, 1.25f);
                    for (int i = 0; i <= n; i++)
                    {
                        Vector3 p = Vector3.Lerp(ripFrom, ripEnd, i / (float)n);
                        float when = actAt + 1.5f + 2.6f * i / n;
                        Hazard(Zone, null, p, p, now, when - 0.15f, when + 0.5f, 30f, 62f, Vector3.one, "bmark", 0);
                    }
                }
                if (t < 1.5f && now > nextDust) { nextDust = now + 0.12f; Dust(feet + Ahead(facing + 180f) * 14f, 18f); Burst("brock", feet, 2, 14f, 2.5f); }       // it paws the ground
                if (Cue(1, 1.5f)) { Sfx.Play("crash", feet, 1f, 800f, 1f); Sfx.Play("ripgrowl", mouth, 1f, 700f, 1.4f); ShakeHands(1f, 0.5f); QuakeWave(feet, 16, 50f, 12f); }
                if (t > 1.5f && t < 4.2f && now > nextDust)
                {
                    nextDust = now + 0.07f;
                    Dust(feet + Random.insideUnitSphere * 16f, 26f);
                    AddBit("brock", feet, Up(Random.insideUnitSphere * 22f, 14f), 1.6f, Random.Range(1.5f, 3.5f), 0.02f, true);
                    ShakeHands(0.6f, 0.1f);
                }
                if (Cue(2, 4.1f)) { Sfx.Play("crash", feet, 1f, 800f, 0.8f); QuakeWave(feet, 24, 70f, 14f); ShakeHands(1f, 0.5f); }
            }
            else if (act == A4 && ripPick >= 0)          // it leaps to a bridge of the map, tears it out with its towers, jumps, and throws it down
            {
                Vector3 b0 = Rip.BridgeAt(ripPick);
                float jump = t > 2.6f && t < 4.5f ? Mathf.Sin(Mathf.Clamp01((t - 2.6f) / 1.9f) * Mathf.PI) : 0f;
                Vector3 hands = Up(shown + Ahead(facing) * 6f, K.Top + 4f + 2.2f * K.Scale * jump);
                if (Cue(0, 0f)) { Sfx.Play("riproar", mouth, 1f, 900f, 1.2f); Sfx.Play("launch", feet, 1f, 500f, 0.5f); QuakeWave(feet, 16, 50f, 12f); }
                if (Cue(1, 1.4f)) { Sfx.Play("crash", feet, 1f, 800f, 0.9f); Sfx.Play("tear", b0, 1f, 700f, 1.2f); ShakeHands(1f, 0.4f); QuakeWave(feet, 20, 60f, 14f); }
                if (t > 1.4f && t < 2.3f && now > nextDust) { nextDust = now + 0.08f; Dust(b0 + Random.insideUnitSphere * 22f, 16f); Burst("brock", b0 + Random.insideUnitSphere * 20f, 2, 16f, 3f); }
                if (t >= 1.6f && t < 3.6f) Rip.BridgePut(ripPick, t < 2.4f ? Vector3.Lerp(b0, hands, Sm((t - 1.6f) / 0.8f)) : hands, Quaternion.Euler(10f * Mathf.Sin(t * 5f), facing + 90f, 8f * Mathf.Cos(t * 4f)));
                if (Cue(2, 2.6f)) { Sfx.Play("riproar", mouth, 1f, 800f, 1.2f); QuakeWave(feet, 20, 50f, 12f); Sfx.Play("launch", feet, 1f, 400f, 0.5f); }
                if (Cue(3, 3.6f)) { ripFlung = hands; Hazard(Shot, "lump", hands, aim, now, now + 1.3f, 0f, 72f, 0f, Vector3.one * 0.01f, "bmark", 0); Sfx.Play("throw", hands, 1f, 600f, 0.4f); }
                if (t >= 3.6f && t < 4.9f) Rip.BridgePut(ripPick, Vector3.Lerp(ripFlung, aim, (t - 3.6f) / 1.3f), Quaternion.Euler(t * 300f, facing + 90f, t * 140f));
                if (Cue(4, 4.5f)) { Sfx.Play("ripstep", feet, 1f, 600f, 0.6f); QuakeWave(feet, 20, 50f, 12f); ShakeHands(0.8f, 0.3f); }
                if (Cue(5, 4.9f)) { Rip.BridgeBroke(ripPick); BigLanding(); }
            }
            else if (act == A4)                          // no bridge is left: it tears a keep out of the ground, jumps, and throws it down
            {
                Vector3 hands = Up(shown + Ahead(facing) * 6f, K.Top + 18f + (t > 2f && t < 3.9f ? 2.2f * K.Scale * Mathf.Sin(Mathf.Clamp01((t - 2f) / 1.9f) * Mathf.PI) : 0f));
                if (Cue(0, 0f)) { Sfx.Play("tear", feet, 1f, 600f, 1.2f); Sfx.Play("rumble", feet, 1f, 400f, 0.7f); }
                if (t < 1.2f && now > nextDust) { nextDust = now + 0.1f; Dust(feet + Random.insideUnitSphere * 20f, 16f); Burst("brock", feet + Ahead(facing) * 18f, 2, 16f, 3f); }
                if (Cue(1, 1.2f))
                {
                    ripProp = Thing("ripcastle");
                    if (ripProp != null) ripProp.transform.localScale = Vector3.one * 22f;
                    Sfx.Play("crash", feet, 1f, 600f, 1.3f);
                    Burst("lump", feet + Ahead(facing) * 18f, 10, 22f, 4f);
                    ShakeHands(0.8f, 0.3f);
                }
                if (t >= 1.2f && t < 3f && ripProp != null)
                    ripProp.transform.SetPositionAndRotation(t < 2f ? Vector3.Lerp(Up(feet + Ahead(facing) * 22f, 10f), hands, Sm((t - 1.2f) / 0.8f)) : hands, Quaternion.Euler(8f * Mathf.Sin(t * 5f), facing, 6f * Mathf.Cos(t * 4f)));
                if (Cue(2, 2f)) { Sfx.Play("riproar", mouth, 1f, 800f, 1.2f); QuakeWave(feet, 20, 50f, 12f); Sfx.Play("launch", feet, 1f, 400f, 0.5f); }
                if (Cue(3, 3f))
                {
                    if (ripProp != null) { Object.Destroy(ripProp); ripProp = null; }
                    Hazard(Shot, "ripcastle", hands, aim, now, now + 1.3f, 0f, 72f, 0f, Vector3.one * 22f, "bmark", 0);
                    Sfx.Play("throw", hands, 1f, 600f, 0.4f);
                }
                if (Cue(4, 3.9f)) { Sfx.Play("ripstep", feet, 1f, 600f, 0.6f); QuakeWave(feet, 20, 50f, 12f); ShakeHands(0.8f, 0.3f); }
                if (Cue(5, 4.3f)) BigLanding();
            }
            else if (act == A5)                          // both hands on the ground, and spikes of rock shoot out, row after row
            {
                float mid = YawOf(aim - shown);
                if (Cue(0, 0f)) Sfx.Play("ripgrowl", mouth, 1f, 500f, 1.3f);
                if (Cue(1, 1.1f))
                {
                    int rows = 5 + (ripRegrown >= 2 ? 2 : 0);
                    Sfx.Play("crash", feet, 1f, 700f, 1f); Sfx.Me("quake", 0.5f);
                    ShakeHands(1f, 0.5f);
                    QuakeWave(feet, 16, 50f, 12f);
                    for (int i = 0; i < rows; i++)
                        for (int k = 0; k < 7; k++)
                        {
                            float turn = mid + (i - (rows - 1) * 0.5f) * 17f + Rr() * 5f - 2.5f, high = 22f + Rr() * 12f;
                            Place("earthspike", new Vector3(0f, aim.y - feet.y, 0f) + feet + Ahead(turn) * (34f + k * 22f), now + 0.5f + k * 0.14f, 1.1f, 9f, high, new Vector3(17f, high, 17f), "bmark");
                        }
                    for (int i = 0; i < 6; i++)
                    {
                        float turn = i * 60f + Rr() * 30f;
                        Place("earthspike", aim + Ahead(turn) * (i > 0 ? 16f : 0f), now + 1.7f + i * 0.06f, 1.1f, 9f, 30f, new Vector3(17f, 30f, 17f), "bmark");
                    }
                }
            }
        }

        /// <summary>Both of my hooks hold on to something: where.</summary>
        private static bool HooksAt(out Vector3 left, out Vector3 right)
        {
            left = right = Vector3.zero;
            var pm = PlayerManager.instance;
            var gh = pm != null && pm.player != null ? pm.player.GetComponent<GrapplingHook>() : null;
            if (gh == null || !StaticVariables.leftHooked || !StaticVariables.rightHooked) return false;
            GameObject a = Safe.Get<GameObject>(gh, fHookL), b = Safe.Get<GameObject>(gh, fHookR);
            if (a == null || b == null) return false;
            left = a.transform.position;
            right = b.transform.position;
            return true;
        }

        /// <summary>Everyone, every frame: the wall and the houses, its slabs, its titans, and my own hooks.</summary>
        private static void RipperTick()
        {
            float now = Time.time, age = now - born, dt = Mathf.Min(Time.deltaTime, 0.1f);
            Rip.Drive(Mathf.Clamp01((age - RipTear) / (RipOpen - RipTear)), age >= RipIn ? born + RipIn : 0f);
            Night.Keep();
            HordeTick(dt);
            for (int i = 0; i < 4; i++)
            {
                bool still = health[i] > 0;
                if (had[i] != still)
                {
                    Vector3 c = SpotAt(i);
                    had[i] = still;
                    Sfx.Play(still ? "slam" : "slabrip", c, 1f, 400f, still ? 0.5f : 1f);
                    Burst("brock", c, 14, 18f, 3f);
                    if (!still)                          // it flies to the tower that pulled it off
                    {
                        float far = Vector3.Distance(aim, c);
                        bool pulled = act == HurtAct && now - actAt < 1.5f && far > 20f && far < 600f;
                        Vector3 way = pulled ? aim - c : (c - Up(shown, K.Middle)).normalized * 16f + Vector3.up * 6f;
                        AddBit("wallslab", c, pulled ? Up(way / 0.8f, 4f) : way, pulled ? 0.8f : 4f, 14f, 0.02f, !pulled);
                        for (int k = 0; k < 6; k++) AddBit("brock", c + Random.insideUnitSphere * 4f, way * (pulled ? Random.Range(0.5f, 1f) / 0.8f : 1f) + Random.insideUnitSphere * 6f, 1.6f, Random.Range(1.5f, 3f), 0.02f, true);
                    }
                }
                if (still != legShown[i]) { legShown[i] = still; if (part.TryGetValue("5678"[i], out var slabPart) && slabPart != null) slabPart.gameObject.SetActive(still); }
            }
            int slab = -1, tower = -1;                   // my hooks: one in a slab, the other in a tower of rubble
            if (act != Arrive && ripStage == 2 && HooksAt(out var l, out var r))
            {
                int tl = Rip.Tower(l), tr = Rip.Tower(r);
                for (int k = 0; k < 4 && slab < 0; k++)
                {
                    if (health[k] <= 0) continue;
                    bool lIn = Vector3.Distance(l, SpotAt(k)) < 13f, rIn = Vector3.Distance(r, SpotAt(k)) < 13f;
                    if (lIn && tr >= 0) { slab = k; tower = tr; }
                    else if (rIn && tl >= 0) { slab = k; tower = tl; }
                    else if (lIn && rIn) Word("Both hooks are in the slab. Put one of them into a tower of rubble: then it tears off");
                }
            }
            if (slab < 0)
            {
                if (ripLatch >= 0 && ripHold > 0.4f) Plugin.Show("A hook came loose: one stays in the slab, the other in the tower");
                ripLatch = -1; ripHold = 0f;
                return;
            }
            if (slab != ripLatch || tower != ripTower) { ripLatch = slab; ripTower = tower; ripHold = 0f; Sfx.Me("tink", 0.6f); }
            if (ripHold < 0f) return;                    // it is on its way already
            ripHold += dt;
            ShakeHands(0.4f + 0.5f * Mathf.Clamp01(ripHold / RipHold), 0.1f);
            if (now > ripStrain) { ripStrain = now + 1.5f; Sfx.Me("strain", 0.8f); }
            if (now > ripSaid)
            {
                Vector3 c = SpotAt(slab);
                ripSaid = now + 0.35f;
                Plugin.Show($"The slab on its {SlabNames[slab]} is tearing off... {Mathf.RoundToInt(Mathf.Clamp01(ripHold / RipHold) * 100f)}%");
                Burst("brock", c, 3, 9f, 1.5f);
                Burst("bspark", c, 2, 8f, 1f);
                Dust(Vector3.Lerp(c, Rip.TowerTop(tower), 0.08f), 8f);
            }
            if (ripHold < RipHold) return;
            SayHit(300 + slab + 10 * tower, 1);
            ripHold = -1f;
        }

        private static void RipperLimbs(float t, float w, ref float sl, ref float sr, ref float el, ref float er, ref float zl, ref float zr, ref float hl, ref float hr, ref float kl, ref float kr, ref float pitch, ref float roll, ref float lift, ref float nod)
        {
            if (act == Arrive)
            {
                if (t > RipWalk && t < RipOpen)          // its claws are in the wall, and it pulls it apart
                {
                    float pull = Sm((t - RipTear) / (RipOpen - RipTear));
                    sl = sr = -95f; el = er = -18f - 30f * pull; zl = 8f - 62f * pull; zr = -8f + 62f * pull; pitch = 10f - 14f * pull + (t < RipTear ? 2f * Mathf.Sin(t * 14f) : 0f); nod = -6f;
                }
                else if (t >= RipIn) { float k = Sm((t - RipIn) / 0.5f) * (1f - Sm((t - RipIn - 2.2f) / 0.7f)); sl = sr = -40f * k; zl = -60f * k; zr = 60f * k; el = er = -30f * k; pitch = 16f * k; nod = -20f * k; }
            }
            else if (act == HurtAct)                     // pulled towards the tower that took the slab
            {
                Vector3 way = aim - shown, right = Ahead(facing + 90f), fwd = Ahead(facing);
                float side = Mathf.Clamp((way.x * right.x + way.z * right.z) / 60f, -1f, 1f), front = Mathf.Clamp((way.x * fwd.x + way.z * fwd.z) / 60f, -1f, 1f);
                float k = Sm(t / 0.25f) * (1f - Sm((t - 0.9f) / 1.6f)), shake = Mathf.Sin(t * 16f) * (1f - Mathf.Clamp01(t / 2.4f));
                roll = -26f * side * k + 4f * shake; pitch = 22f * front * k + 5f * shake; sl = sr = -50f * k - 20f; zl = -50f * k; zr = 50f * k; el = er = -60f; nod = 16f * k;
                hl = side > 0f ? -12f * k : 0f; hr = side < 0f ? -12f * k : 0f;
            }
            else if (act == Roar) { float k = Sm(t / 0.6f) * (1f - Sm((t - 4f) / 0.8f)); sl = sr = -40f * k; zl = -60f * k; zr = 60f * k; el = er = -30f * k; pitch = -14f * k; nod = -28f * k; }
            else if (act == A6)                          // arms wide, head back, and then both fists down
            {
                float k = Sm(t / 0.5f) * (1f - Sm((t - 0.8f) / 0.2f)), slam = Sm((t - 0.85f) / 0.15f) * (1f - Sm((t - 2.2f) / 0.5f)), again = Sm((t - 2.6f) / 0.5f) * (1f - Sm((t - 5f) / 0.8f)), tremble = t > 1f && t < 4.4f ? Mathf.Sin(t * 31f) : 0f;
                sl = sr = -150f * k - 30f * slam - 40f * again; zl = -30f * k - 60f * again; zr = 30f * k + 60f * again; el = er = -20f - 40f * slam - 30f * again;
                pitch = -16f * k + 34f * slam - 16f * again + 1.5f * tremble; nod = -24f * k + 10f * slam - 30f * again; kl = kr = 30f * slam; hl = hr = -24f * slam; lift = -0.1f * slam; roll = 1.5f * tremble;
            }
            else if (act == A1 && !Alt) { float up = t < 0.9f ? Sm(t / 0.6f) : 0f, down = t < 2f ? Mathf.Clamp01((t - 0.9f) / 0.2f) : 0f; sl = sr = -170f * up - 40f * down; el = er = -30f * up; pitch = -10f * up + 18f * down; }
            else if (act == A1) { float k = Sm(t / 0.4f) * (1f - Sm((t - 2.4f) / 0.8f)); sl = sr = -150f * k; zl = -34f * k; zr = 34f * k; el = er = -14f * k; pitch = -18f * k; nod = -34f * k; }
            else if (act == A2 && !Alt) { float up = t < 1.6f ? Sm(t / 1.2f) : 0f, down = t < 2.4f ? Mathf.Clamp01((t - 1.6f) / 0.12f) : 0f; hr = -70f * up; kr = 80f * up; pitch = -6f * up + 10f * down; roll = -5f * up; sl = sr = -20f * down; }
            else if (act == A2)                          // both fists, three times
            {
                float beat = t < 1.3f ? t / 1.3f : Mathf.Repeat(t - 1.3f, 0.75f) / 0.75f, up = t < 1.3f ? Sm(beat / 0.8f) : t < 2.9f ? Sm((beat - 0.15f) / 0.6f) : 0f, down = t < 3.4f ? 1f - up : Sm((4f - t) / 0.6f);
                sl = sr = -160f * up - 28f * down; el = er = -30f * up - 20f * down; pitch = -10f * up + 36f * down; kl = kr = 34f * down; hl = hr = -30f * down; lift = -0.12f * down; nod = 12f * down;
            }
            else if (act == A3 && !Alt) { float back = t < 1.4f ? Sm(t / 1.2f) : 0f, sweep = t < 2.6f ? Mathf.Clamp01((t - 1.4f) / 0.5f) : 0f; sr = -70f * (back + sweep); zr = 70f * back - 80f * sweep; er = -15f; pitch = 22f * (back + sweep); roll = 10f * back - 14f * sweep; sl = -20f; }
            else if (act == A3)                          // it leans forward, arms back, and turns its chest from one side to the other
            {
                float k = Sm(t / 0.9f) * (1f - Sm((t - 3.1f) / 0.6f)), turn = Mathf.Clamp01((t - 1.2f) / 1.76f) * 2f - 1f;
                pitch = 30f * k; sl = sr = 50f * k; zl = -30f * k; zr = 30f * k; el = er = -30f * k; nod = -22f * k; roll = -12f * turn * k; kl = kr = 16f * k; hl = hr = -14f * k;
            }
            else if (act == A4 && Alt)                   // head down, arms back, and it runs
            {
                float k = Sm(t / 1.2f) * (1f - Sm((t - 4.2f) / 0.8f)), run = t > 1.5f && t < 4.1f ? 1f : 0f, paw = t < 1.5f ? Mathf.Max(0f, Mathf.Sin(t * 9f)) : 0f, s = Mathf.Sin(t * 11f);
                pitch = 34f * k; nod = -26f * k; sl = sr = 60f * k; zl = -24f * k; zr = 24f * k; el = er = -50f * k;
                hl = -38f * s * run - 10f * k; hr = 38f * s * run - 10f * k - 40f * paw; kl = 30f * run + 24f * Mathf.Max(0f, s) * run; kr = 30f * run + 24f * Mathf.Max(0f, -s) * run + 60f * paw;
                lift = 0.08f * Mathf.Abs(s) * run; roll = 3f * s * run;
            }
            else if (act == A4)                          // (the leap to the bridge,) down to the ground, up with it, the jump, the throw
            {
                float leap = ripPick >= 0 && t < 1.4f ? Mathf.Sin(t / 1.4f * Mathf.PI) : 0f;
                if (ripPick >= 0) t -= 0.6f;
                float down = Sm(t / 0.6f) * (1f - Sm((t - 1.2f) / 0.7f)), hold = Sm((t - 1.3f) / 0.7f) * (1f - Sm((t - 3f) / 0.15f)), jump = t > 2f && t < 3.9f ? Mathf.Sin(Mathf.Clamp01((t - 2f) / 1.9f) * Mathf.PI) : 0f;
                float thrown = Sm((t - 3f) / 0.15f) * (1f - Sm((t - 3.6f) / 0.8f)), land = Sm((t - 3.8f) / 0.12f) * (1f - Sm((t - 4.2f) / 1.2f)), crouch = Sm((t - 1.6f) / 0.4f) * (1f - Sm((t - 2f) / 0.12f));
                pitch = 42f * down - 10f * hold + 30f * thrown + 10f * land; sl = sr = -60f * down - 172f * hold - 60f * thrown; el = er = -30f * down - 10f * hold; zl = -14f * hold; zr = 14f * hold;
                kl = kr = 50f * down + 46f * crouch + 44f * land - 20f * jump; hl = hr = -44f * down - 40f * crouch - 38f * land + 10f * jump; lift = 2.2f * jump - 0.16f * (down + crouch + land) + 1.1f * leap; nod = -10f * hold + 16f * thrown;
            }
            else if (act == A5)                          // both arms up, and down on the ground
            {
                float up = Sm(t / 0.8f) * (1f - Sm((t - 0.95f) / 0.14f)), down = Sm((t - 0.95f) / 0.14f) * (1f - Sm((t - 3.2f) / 0.9f)), tremble = t > 1.1f && t < 3f ? Mathf.Sin(t * 34f) : 0f;
                sl = sr = -165f * up - 24f * down; zl = -12f * up; zr = 12f * up; el = er = -20f * up - 16f * down; pitch = -14f * up + 40f * down + tremble; kl = kr = 40f * down; hl = hr = -36f * down; lift = -0.14f * down; nod = 14f * down;
            }
            else if (ripStage == 1) { pitch = 6f + 2f * Mathf.Sin(w * 0.4f); sl = sr = -10f; el = er = -24f; nod = 8f * Mathf.Sin(w * 0.25f); }       // it waits outside, bent forward, and looks in through the hole
        }
    }
}
