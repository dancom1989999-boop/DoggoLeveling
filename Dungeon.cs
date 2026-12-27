// The dungeon: a game for everyone together. Each round is a new room full of goblins and skeletons, and every third room has a mini boss:
// the Goblin Chief or the Bone Knight. You fight on foot with your blades. A hit sends you back to the door and costs the team a heart.
// The host moves the monsters and counts; everyone's own game says whether they were hit. The rooms are in art/dungeon.txt.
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
        private const int Goblin = 0, Skeleton = 1, Chief = 2, Knight = 3, Most = 16;
        internal const string RoomKey = "dgRoom";
        private static readonly string[] ModelOf = { "goblin", "skeleton", "chief", "knight" }, NameOf = { "goblin", "skeleton", "Goblin Chief", "Bone Knight" };
        private static readonly float[] SizeOf = { 1f, 1f, 2.8f, 2.4f }, TallOf = { 1.15f, 1.8f, 3.2f, 4.3f }, WideOf = { 0.45f, 0.5f, 1.2f, 1.2f };
        private static readonly float[,] Gates = { { -12f, 22f }, { 0f, 22f }, { 12f, 22f }, { -22f, 6f }, { 22f, 6f } };

        // What the host knows. State: 0 walks, 1 stands and strikes, 2 charges.
        private sealed class Mon { internal int Id, Type, Hp, Max, State; internal float X, Z, Yaw, Gx, Gz, Next, Until; }
        private static readonly List<Mon> mons = new List<Mon>();
        private static bool on;
        private static int room, hearts, toSpawn, phase, nextId = 1, crowd = 1;
        private static float nextSpawn, nextSend, nextFull, nextRoom, heard;

        // What everyone sees.
        private sealed class View
        {
            internal int Id, Type;
            internal float X, Z, Yaw, Sx, Sz, Syaw, Hp, Seen, Strike = -99f;
            internal GameObject Go;
            internal readonly Dictionary<char, Transform> Part = new Dictionary<char, Transform>();
        }
        private static readonly List<View> views = new List<View>();
        private static int seenRoom, seenHearts, seenLeft, seenPhase = 2;
        private static float mySafe;
        private static readonly float[] nextCut = new float[2];

        internal static bool On => on;
        private static int Me => PhotonNetwork.InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : 1;
        private static bool Here => Gym.Here && Gym.Kind == "dungeon";
        private static bool BossRoom(int n) => n % 3 == 0;
        private static Vector3 World(float x, float y, float z) => Gym.Place + new Vector3(x, y, z);
        private static int ShownRoom => on ? room : seenRoom;

        internal static string Status()
        {
            if (seenPhase == 2 && !on) return "The dungeon is closed. Start it on the Games page: pick Dungeon.";
            return $"Room {ShownRoom}{(BossRoom(ShownRoom) ? " (mini boss)" : "")}. {seenLeft} monster{(seenLeft == 1 ? "" : "s")} left. {seenHearts} heart{(seenHearts == 1 ? "" : "s")}";
        }

        /// <summary>The room is rebuilt or gone: its monsters too.</summary>
        internal static void Clear()
        {
            foreach (var v in views) if (v.Go != null) Object.Destroy(v.Go);
            views.Clear();
            seenPhase = 2;
        }

        // ---- the host ----

        private static void Send(bool sure)
        {
            var f = new float[mons.Count * 6];
            int n = 0;
            foreach (var m in mons) { f[n++] = m.Id; f[n++] = m.Type; f[n++] = m.X; f[n++] = m.Z; f[n++] = m.Yaw; f[n++] = m.Hp / (float)m.Max; }
            nextSend = Time.time + 0.2f;
            if (Time.time > nextFull) { nextFull = Time.time + 2f; sure = true; }
            heard = Time.time;
            int left = toSpawn + mons.Count;
            if (sure) Link.SendOwn("dun", room, hearts, left, phase, f); else Link.SendFast("dun", room, hearts, left, phase, f);
            Heard(room, hearts, left, phase, f);
        }

        /// <summary>What the host says is in the room now.</summary>
        private static void Heard(int nowRoom, int nowHearts, int left, int nowPhase, float[] f)
        {
            seenRoom = nowRoom; seenHearts = nowHearts; seenLeft = left; seenPhase = nowPhase;
            foreach (var v in views) v.Hp = -1f;
            for (int k = 0; k + 5 < f.Length; k += 6)
            {
                int id = (int)f[k], type = (int)f[k + 1];
                if (id <= 0 || type < 0 || type > Knight || !(Mathf.Abs(f[k + 2]) < 30f) || !(Mathf.Abs(f[k + 3]) < 30f) || !(Mathf.Abs(f[k + 4]) < 100000f)) continue;
                var v = views.Find(x => x.Id == id);
                if (v == null)
                {
                    if (views.Count >= Most) continue;
                    v = new View { Id = id, Sx = f[k + 2], Sz = f[k + 3], Syaw = f[k + 4] };
                    views.Add(v);
                }
                v.Type = type; v.X = f[k + 2]; v.Z = f[k + 3]; v.Yaw = f[k + 4]; v.Hp = f[k + 5]; v.Seen = Time.time;
            }
        }

        private static void Spawn(int type, float x, float z)
        {
            if (mons.Count >= Most) return;
            float tier = 1f + 0.15f * (room - 1);
            int hp = Mathf.RoundToInt(type == Goblin ? 300f * tier : type == Skeleton ? 500f * tier : (type == Chief ? 7000f : 9000f) * (1f + 0.6f * (crowd - 1)) * (1f + 0.1f * (room - 3)));
            mons.Add(new Mon { Id = nextId++, Type = type, Hp = hp, Max = hp, X = x, Z = z, Yaw = 180f, Next = Time.time + 1.5f });
        }

        private static void StartRoom(int n)
        {
            room = n;
            phase = 0;
            mons.Clear();
            PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable { { RoomKey, room } });
            bool boss = BossRoom(n);
            toSpawn = Mathf.Min(boss ? 3 + crowd : 4 + 2 * n + 2 * crowd, 30);
            nextSpawn = Time.time + 4f;
            int who = n / 3 % 2 == 1 ? Chief : Knight;
            if (boss) Spawn(who, 0f, 14f);
            Link.Announce(boss ? $"Room {n}: the {NameOf[who]} is waiting for you!" : $"Room {n}. They are coming!");
            Send(true);
        }

        internal static void Begin(int players)
        {
            on = true;
            crowd = Mathf.Max(1, players);
            hearts = 3 + 2 * crowd;
            nextId = 1;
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
            Link.SendOwn("dunatk", m.Id, kind, from, to);
            Show(m.Id, kind, from, to);
        }

        private static void LoseHeart(int who)
        {
            if (!on || phase != 0) return;
            hearts--;
            Link.Announce(hearts > 0 ? $"{Games.Name(who)} was hit! {hearts} heart{(hearts == 1 ? "" : "s")} left" : $"{Games.Name(who)} was hit. No hearts left!");
            Send(true);
        }

        private static void Damage(int id, int amount)
        {
            var m = mons.Find(x => x.Id == id);
            if (m == null || !on) return;
            m.Hp -= Mathf.Max(1, amount);
            if (m.Hp <= 0)
            {
                if (m.Type >= Chief) Link.Announce($"The {NameOf[m.Type]} is beaten!");
                mons.Remove(m);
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
                Link.Announce($"The dungeon won. You got to room {room}");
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
            if (phase == 1) { if (now > nextRoom) StartRoom(room + 1); return true; }
            if (toSpawn > 0 && now > nextSpawn && mons.Count < (BossRoom(room) ? 6 : 8))
            {
                int g = UnityEngine.Random.Range(0, 5);
                nextSpawn = now + 0.8f;
                toSpawn--;
                Spawn(room > 1 && UnityEngine.Random.value < 0.4f ? Skeleton : Goblin, Gates[g, 0] + UnityEngine.Random.Range(-1f, 1f), Gates[g, 1] + UnityEngine.Random.Range(-0.5f, 0.5f));
            }
            if (toSpawn == 0 && mons.Count == 0)
            {
                bool boss = BossRoom(room);
                phase = 1;
                nextRoom = now + 7f;
                if (boss) hearts += 2;
                Link.Announce(boss ? $"Room {room} cleared! 2 hearts back. The next door opens..." : $"Room {room} cleared! The next door opens...");
                Link.SendOwn("dunclear", room, boss);
                Cleared(room, boss);
                Send(true);
                return true;
            }
            var obs = Gym.Obstacles;
            for (int i = 0; i < mons.Count; i++)
            {
                var m = mons[i];
                int t = 0;
                for (int k = 1; k < at.Count; k++) if (Far(at[k], m) < Far(at[t], m)) t = k;
                float dx = at[t].x - m.X, dz = at[t].z - m.Z, d = Mathf.Sqrt(dx * dx + dz * dz), speed = 0f, wx = 0f, wz = 0f;
                if (d > 0.01f) { wx = dx / d; wz = dz / d; }
                Vector3 me = new Vector3(m.X, 0f, m.Z), you = new Vector3(at[t].x, 0f, at[t].z), face = new Vector3(at[t].x, at[t].y - 0.3f, at[t].z);
                if (m.State != 0 && now > m.Until) m.State = 0;
                if (m.State == 2) { wx = m.Gx; wz = m.Gz; speed = 14f; }
                else if (m.State == 0)
                {
                    m.Yaw = Mathf.Atan2(wx, wz) * Mathf.Rad2Deg;
                    if (m.Type == Goblin)
                    {
                        speed = Mathf.Min(5.2f + 0.15f * room, 7.5f);
                        if (d < 1.7f) { speed = 0f; if (now > m.Next) { m.Next = now + 1.6f; m.State = 1; m.Until = now + 0.8f; Attack(m, 0, me, you); } }
                    }
                    else if (m.Type == Skeleton)
                    {
                        speed = d > 13f ? 3f : d < 7f ? -2.5f : 0f;
                        if (now > m.Next && d < 22f) { m.Next = now + 2.8f + UnityEngine.Random.Range(0f, 0.8f); m.State = 1; m.Until = now + 0.5f; Attack(m, 1, me + Vector3.up * 1.5f, face); }
                    }
                    else if (m.Type == Chief)
                    {
                        speed = 3.6f;
                        if (now >= m.Next)
                        {
                            if (d < 6f) { m.Next = now + 3.2f; m.State = 1; m.Until = now + 1.6f; Attack(m, 2, me, you); }
                            else
                            {
                                float far = Mathf.Min(d + 4f, 18f);
                                m.Next = now + 4.5f; m.State = 2; m.Until = now + far / 14f; m.Gx = wx; m.Gz = wz;
                                Attack(m, 3, me, new Vector3(m.X + wx * far, 0f, m.Z + wz * far));
                            }
                        }
                    }
                    else
                    {
                        speed = 3.2f;
                        if (now >= m.Next)
                        {
                            if (d < 5f) { m.Next = now + 3f; m.State = 1; m.Until = now + 1.5f; Attack(m, 4, me, you); }
                            else { m.Next = now + 4f; m.State = 1; m.Until = now + 0.7f; Attack(m, 5, me + Vector3.up * 3f, face); }
                        }
                    }
                }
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
                m.X = Mathf.Clamp(m.X, -22.8f, 22.8f);
                m.Z = Mathf.Clamp(m.Z, -22.8f, 22.8f);
            }
            if (now > nextSend) Send(false);
            return true;
        }

        private static float Far(Vector3 p, Mon m) => (p.x - m.X) * (p.x - m.X) + (p.z - m.Z) * (p.z - m.Z);

        // ---- everyone ----

        /// <summary>Something in the dungeon got me.</summary>
        internal static void HitMe()
        {
            if (Time.time < mySafe || !Here || !Gym.Inside || seenPhase != 0) return;
            mySafe = Time.time + 3f;
            Sfx.Me("ko", 0.8f);
            Plugin.Show("A monster got you! Back to the door");
            Admin.Place(Gym.Place + Gym.Spot(0, UnityEngine.Random.Range(0, 10)), true);
            if (Games.Host) LoseHeart(Me); else Link.SendOwn("dunhurt");
        }

        private static void Cleared(int n, bool boss)
        {
            if (!Gym.Inside) return;
            Sfx.Me("flagwin", 0.7f);
            Progress.DungeonRoom(n, boss);
        }

        /// <summary>What a monster does now: everyone sees it and can still get out of the way.</summary>
        private static void Show(int id, int kind, Vector3 from, Vector3 to)
        {
            float now = Time.time;
            Vector3 a = Gym.Place + from, b = Gym.Place + to;
            var v = views.Find(x => x.Id == id);
            if (v != null) v.Strike = now;
            if (kind == 0) Beasts.Hazard(Beasts.Zone, null, a, a, now, now + 0.45f, now + 0.65f, 1.9f, 2.6f, Vector3.one, "bmark", 2);
            else if (kind == 1)
            {
                Beasts.Hazard(Beasts.Shot, "bbone", a, b, now + 0.3f, now + 0.3f + Vector3.Distance(a, b) / 16f, 0f, 1f, 0.3f, Vector3.one * 1.3f, null, 2);
                Sfx.Play("throw", a, 0.7f, 6f, 1.5f);
            }
            else if (kind == 2) { Beasts.Hazard(Beasts.Zone, null, b, b, now, now + 1f, now + 1.25f, 5f, 3f, Vector3.one, "bmark", 2); Sfx.Play("growl", a, 1f, 14f, 1.6f); }
            else if (kind == 3)
            {
                float takes = Vector3.Distance(a, b) / 56f;
                for (int i = 1; i <= 4; i++) { var p = Vector3.Lerp(a, b, i / 4f); Beasts.Hazard(Beasts.Zone, null, p, p, now, now + 0.25f + i * takes, now + 0.5f + i * takes, 2.6f, 4f, Vector3.one, "bmark", 2); }
                Sfx.Play("roar", a, 1f, 14f, 1.8f);
            }
            else if (kind == 4) { Beasts.Hazard(Beasts.Zone, null, a, a, now, now + 0.9f, now + 1.2f, 5.5f, 4.5f, Vector3.one, "bmark", 2); Sfx.Play("growl", a, 1f, 14f, 0.9f); }
            else if (kind == 5)
            {
                Vector3 side = Vector3.Cross(b - a, Vector3.up).normalized;
                for (int i = -2; i <= 2; i++)
                {
                    var p = b + side * (i * 2.2f);
                    float wait = 0.4f + (i + 2) * 0.08f;
                    Beasts.Hazard(Beasts.Shot, "bbone", a, p, now + wait, now + wait + Vector3.Distance(a, p) / 16f, 0f, 1f, 0.3f, Vector3.one * 2f, null, 2);
                }
                Sfx.Play("throw", a, 1f, 10f, 0.8f);
            }
        }

        private static void Turn(View v, char g, float x)
        {
            if (v.Part.TryGetValue(g, out var tr) && tr != null) tr.localRotation = Quaternion.Euler(x, 0f, 0f);
        }

        internal static void Tick()
        {
            float now = Time.time, dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (!Games.Host && on) { on = false; mons.Clear(); }
            if (!Here || (!Games.Host && now - heard > 8f))
            {
                if (views.Count > 0) { foreach (var v in views) if (v.Go != null) Object.Destroy(v.Go); views.Clear(); }
                if (!Here) seenPhase = 2;
                return;
            }
            var pm = PlayerManager.instance;
            bool have = pm != null && Gym.Inside;
            for (int i = views.Count - 1; i >= 0; i--)
            {
                var v = views[i];
                Vector3 p = World(v.Sx, 0f, v.Sz);
                if (v.Hp <= 0f || now - v.Seen > 3f)     // it falls apart
                {
                    if (v.Hp <= 0f)
                    {
                        bool bones = v.Type == Skeleton || v.Type == Knight;
                        for (int k = 0; k < (v.Type >= Chief ? 10 : 4); k++)
                            Beasts.AddBit(bones ? "bbone" : "bgoo", p + Vector3.up * (TallOf[v.Type] * 0.5f), UnityEngine.Random.insideUnitSphere * 5f + Vector3.up * 3f, 1.2f, v.Type >= Chief ? 1.2f : 0.5f, 0.02f, true);
                        Sfx.Play("break", p, 0.8f, 6f, v.Type >= Chief ? 0.8f : 1.6f);
                    }
                    if (v.Go != null) Object.Destroy(v.Go);
                    views.RemoveAt(i);
                    continue;
                }
                if (v.Go == null)
                {
                    v.Part.Clear();
                    v.Go = Beasts.Build(ModelOf[v.Type], "bhlr12", v.Part);
                    if (v.Go == null) continue;
                    v.Go.transform.localScale = Vector3.one * SizeOf[v.Type];
                }
                float beforeX = v.Sx, beforeZ = v.Sz, ease = 1f - Mathf.Exp(-12f * dt);
                v.Sx += (v.X - v.Sx) * ease;
                v.Sz += (v.Z - v.Sz) * ease;
                v.Syaw += Mathf.DeltaAngle(v.Syaw, v.Yaw) * ease;
                float speed = Mathf.Sqrt((v.Sx - beforeX) * (v.Sx - beforeX) + (v.Sz - beforeZ) * (v.Sz - beforeZ)) / Mathf.Max(dt, 0.001f);
                float swing = Mathf.Sin(now * (v.Type >= Chief ? 7f : 12f)) * Mathf.Clamp01(speed / 2f) * 38f, since = now - v.Strike;
                float arm = since < 0.45f ? -130f * Mathf.SmoothStep(0f, 1f, since / 0.4f) : since < 0.8f ? -130f + 170f * Mathf.SmoothStep(0f, 1f, (since - 0.45f) / 0.12f) : 0f;
                p = World(v.Sx, Mathf.Abs(swing) * 0.002f, v.Sz);
                v.Go.transform.SetPositionAndRotation(p, Quaternion.Euler(since < 0.8f ? -6f : 0f, v.Syaw, 0f));
                Turn(v, '1', swing); Turn(v, '2', -swing); Turn(v, 'l', swing * 0.8f); Turn(v, 'r', since < 0.8f ? arm : -swing * 0.8f);
                if (!have || StaticVariables.killed) continue;
                for (int h = 0; h < 2; h++)              // my blades
                {
                    float force = h == 0 ? StaticVariables.leftForce : StaticVariables.rightForce;
                    var blade = h == 0 ? pm.leftBlade : pm.rightBlade;
                    if (force < 150f || now < nextCut[h] || blade == null || !blade.activeInHierarchy) continue;
                    var r = blade.GetComponentInChildren<Renderer>();
                    Vector3 b = r != null ? r.bounds.center : blade.transform.position, c = p + Vector3.up * Mathf.Clamp(b.y - p.y, 0.2f, TallOf[v.Type]);
                    if (Vector3.Distance(b, c) > WideOf[v.Type] + 0.45f) continue;
                    nextCut[h] = now + 0.3f;
                    int amount = Mathf.RoundToInt(Mathf.Min(force, 1000000f));
                    Sfx.Play("tink", c, 0.9f, 4f, UnityEngine.Random.Range(0.9f, 1.2f));
                    Beasts.AddBit("bspark", c, UnityEngine.Random.insideUnitSphere + Vector3.up * 2f, 0.5f, 0.25f, 0.02f, true);
                    if (v.Type >= Chief) Plugin.Show($"{NameOf[v.Type]} hit! {amount}");
                    if (Games.Host) Damage(v.Id, amount); else Link.SendOwn("dunhit", v.Id, amount);
                }
            }
        }

        // ---- messages ----

        /// <summary>True if the message was one of these.</summary>
        internal static bool Message(PunPlayer from, string what, object[] d)
        {
            if (!what.StartsWith("dun", StringComparison.Ordinal)) return false;
            bool host = from.IsMasterClient;
            if (what == "dun")
            {
                if (!host || Games.Host || d.Length < 6 || !(d[1] is int nowRoom) || !(d[2] is int nowHearts) || !(d[3] is int left) || !(d[4] is int nowPhase) || !(d[5] is float[] f) || f.Length % 6 != 0 || f.Length > Most * 6) return true;
                int was = seenRoom;
                heard = Time.time;
                Heard(nowRoom, nowHearts, left, nowPhase, f);
                if (seenRoom != was && was != 0 && Here && Gym.Inside) Gym.GoTo(Gym.Spot(0, Me % 10));         // a new room: back to the door
            }
            else if (what == "dunatk")
            {
                if (host && !Games.Host && Here && d.Length > 4 && d[1] is int id && d[2] is int kind && d[3] is Vector3 a && d[4] is Vector3 b && a.sqrMagnitude < 3600f && b.sqrMagnitude < 3600f) Show(id, kind, a, b);
            }
            else if (what == "dunhit") { if (Games.Host && d.Length > 2 && d[1] is int id && d[2] is int amount && Link.Ready(from, "dunhit", 0.1f)) Damage(id, amount); }
            else if (what == "dunhurt") { if (Games.Host && Link.Ready(from, "dunhurt", 2f)) LoseHeart(from.ActorNumber); }
            else if (what == "dunclear") { if (host && d.Length > 2 && d[1] is int n && d[2] is bool boss && Link.Ready(from, "dunclear", 5f)) Cleared(n, boss); }
            else if (what == "dunover") { if (host) seenPhase = 2; }
            return true;
        }
    }
}
