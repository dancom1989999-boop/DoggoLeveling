// The game's own titans. They have to see you before they come after you, and they lose you when they have not seen you for a while.
// While there is a boss the game makes no new ones. And one of nine is a Super Abnormal: an abnormal that has gone mad (how it moves: Crazy.cs).
// The same as titans.c of the Quest version.
using System;
using System.Collections.Generic;
using System.Reflection;
using AoQShared;
using HarmonyLib;
using Photon.Pun;
using Prefabs.WarhammerTitan.Scripts;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;
using PunPlayer = Photon.Realtime.Player;
using Random = UnityEngine.Random;

namespace DoggoLeveling
{
    internal static class Titans
    {
        private const int Noticed = 1, Killed = 6;             // what the game tells a titan: here is somebody; it has killed me
        private const float Forgets = 7f;                      // seconds without seeing you

        internal static void Init(Harmony h)
        {
            var me = typeof(Titans);
            foreach (var t in new[] { typeof(TitanAI_Multi), typeof(TitanAI), typeof(CrawlerAIMulti), typeof(CrawlerAI) })
                Safe.Patch(h, Safe.Method(t, "TriggerDetected"), prefix: Safe.Hook(me, nameof(NoticePrefix)));
            Safe.Patch(h, Safe.Method(typeof(TitanAI_Multi), "LoseAggro_RPC"), prefix: Safe.Hook(me, nameof(LostPrefix)));
            Safe.Patch(h, Safe.Method(typeof(CrawlerAIMulti), "CrawlLoseAggro_RPC"), prefix: Safe.Hook(me, nameof(LostPrefix)));
            fMax = Safe.Field(typeof(NetworkSceneController), "maxTitans");
            fMax1 = Safe.Field(typeof(Scoring), "maxTitans");
            fNow1 = Safe.Field(typeof(Scoring), "currentTitans");
            mMore1 = Safe.Method(typeof(Scoring), "SpawnNewTitan", Type.EmptyTypes);
            Safe.Patch(h, mMore1, prefix: Safe.Hook(me, nameof(MorePrefix)));
            canLose = Rpc(typeof(TitanAI_Multi), "LoseAggro_RPC");
            canLoseCrawl = Rpc(typeof(CrawlerAIMulti), "CrawlLoseAggro_RPC");
        }

        private static bool canLose, canLoseCrawl;    // not every version of the game has these messages

        private static bool Rpc(Type t, string name, params Type[] args) { var m = Safe.Method(t, name, args); return m != null && m.IsDefined(typeof(PunRPC), true); }

        internal static void Clear()
        {
            if (held != null) Safe.Set(held, fMax, maxWas);    // if it lives on in the next level
            alone = false; missed = 0; theirsWas = 0;
            waits.Clear(); seen.Clear(); supers.Clear(); looked.Clear(); held = null; bossSince = 0f;
        }

        // ---- what they can see ----

        private static readonly RaycastHit[] hits = new RaycastHit[32];
        private static readonly Dictionary<int, Renderer> bodies = new Dictionary<int, Renderer>();
        private static readonly Dictionary<Type, FieldInfo[]> known = new Dictionary<Type, FieldInfo[]>();

        /// <summary>agent, target, path, playerPosTarget, walkSpeed, runSpeed, anim. The single player ones have no playerPosTarget.</summary>
        private static FieldInfo[] Of(Component t)
        {
            var type = t.GetType();
            if (known.TryGetValue(type, out var f)) return f;
            bool multi = t is TitanAI_Multi || t is CrawlerAIMulti;
            return known[type] = new[]
            {
                Safe.Field(type, "agent"), Safe.Field(type, "target"), Safe.Field(type, "path"), multi ? Safe.Field(type, "playerPosTarget") : null,
                Safe.Field(type, "walkSpeed"), Safe.Field(type, "runSpeed"), t is TitanAI || t is TitanAI_Multi ? Safe.Field(type, "anim") : null
            };
        }

        private static Transform Quarry(Component t) { var f = Of(t)[3]; return f != null ? Safe.Get<Transform>(t, f) : null; }

        /// <summary>Which player is it after? His own object, so it doesn't matter where the middle of that is.</summary>
        private static NetworkAssign Owner(Transform q) { var na = q.GetComponentInParent<NetworkAssign>(); return na != null && na.photonView != null ? na : null; }
        private static bool Me(Transform q, Vector3 head) { var na = Owner(q); return na != null ? na.photonView.IsMine : Vector3.Distance(q.position, head) <= 6f; }

        private static Renderer Body(Component t)
        {
            int id = t.GetInstanceID();
            if (bodies.TryGetValue(id, out var r) && r != null) return r;
            if (bodies.Count > 200) bodies.Clear();
            return bodies[id] = t.GetComponentInChildren<SkinnedMeshRenderer>();
        }

        private static Vector3 Eyes(Component t)
        {
            var r = Body(t);
            var p = t.transform.position;
            if (r == null) return p + Vector3.up * (4f * t.transform.lossyScale.y);
            var b = r.bounds;
            return new Vector3(p.x, b.max.y - b.size.y * 0.1f, p.z);
        }

        private static bool Blocked(Vector3 from, Vector3 to, Component t)
        {
            var way = to - from;
            float far = way.magnitude;
            if (far < 1f) return false;
            var pm = PlayerManager.instance;
            int n = Physics.RaycastNonAlloc(from, way / far, hits, far - 0.4f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)                        // titans and players hide nobody
            {
                var c = hits[i].collider;
                if (c == null || c.transform.root == t.transform.root) continue;
                if (pm != null && pm.player != null && c.transform.IsChildOf(pm.player.transform)) continue;
                if (c.GetComponentInParent<PhotonView>() != null || c.GetComponentInParent<TitanAI>() != null || c.GetComponentInParent<CrawlerAI>() != null) continue;
                return true;
            }
            return false;
        }

        private static bool Sees(Component t, Vector3 head) { var e = Eyes(t); return !Blocked(e, head, t) || !Blocked(e, head + Vector3.down * 0.9f, t); }

        private static bool MyHead(out Vector3 at)
        {
            var pm = PlayerManager.instance;
            bool have = pm != null && pm.centerEyeAnchor != null;
            at = have ? pm.centerEyeAnchor.transform.position : Vector3.zero;
            return have;
        }

        // ---- noticing: this runs on the machine of the player who came near ----

        private sealed class Wait { internal Component T; internal float Far; }
        private static readonly List<Wait> waits = new List<Wait>();
        private static bool telling;
        private static float nextWait, nextChase, nextLook, nextHold;

        private static bool NoticePrefix(Component __instance, int __0)
        {
            try
            {
                if (__0 == Killed) Ate(__instance);
                if (__0 != Noticed || telling || __instance == null || __instance is TitanAI_Multi m && Mountain.Is(m) || !MyHead(out var head) || Sees(__instance, head)) return true;
                Watch(__instance, Vector3.Distance(__instance.transform.position, head));
                return false;
            }
            catch (Exception e) { Safe.WarnOnce("sight", "what titans see: " + e.Message); return true; }
        }

        /// <summary>It can't see me yet: as soon as it can, it notices me.</summary>
        private static void Watch(Component t, float far)
        {
            foreach (var w in waits) if (w.T == t) { w.Far = Mathf.Max(w.Far, far); return; }
            if (waits.Count < 60) waits.Add(new Wait { T = t, Far = far });
        }

        private static void LostPrefix(Component __instance)
        {
            try
            {
                var q = Quarry(__instance);
                if (q == null || !MyHead(out var head) || !Me(q, head) || Sees(__instance, head)) return;
                Watch(__instance, Mathf.Min(Vector3.Distance(__instance.transform.position, head), 70f));      // it lost me, but I am still near
            }
            catch (Exception e) { Safe.WarnOnce("sight", "what titans see: " + e.Message); }
        }

        private static void WaitTick()
        {
            if (waits.Count == 0 || !MyHead(out var head)) return;
            for (int i = waits.Count - 1; i >= 0; i--)
            {
                var w = waits[i];
                var q = w.T != null ? Quarry(w.T) : null;
                if (w.T == null || Plugin.Dead(w.T) || q != null && Me(q, head) || Vector3.Distance(w.T.transform.position, head) > w.Far * 1.15f + 6f) { waits.RemoveAt(i); continue; }
                if (q != null || StaticVariables.killed || !Sees(w.T, head)) continue;      // busy with somebody else: later
                waits.RemoveAt(i);
                telling = true;
                try
                {
                    if (w.T is TitanAI_Multi a) a.TriggerDetected(Noticed);
                    else if (w.T is CrawlerAIMulti b) b.TriggerDetected(Noticed);
                    else if (w.T is TitanAI c) c.TriggerDetected(Noticed);
                    else if (w.T is CrawlerAI d) d.TriggerDetected(Noticed);
                }
                finally { telling = false; }
            }
        }

        // ---- losing: this runs on the host, who moves the titans ----

        private static readonly Dictionary<int, float> seen = new Dictionary<int, float>();

        private static void ChaseTick(List<Component> all)
        {
            float now = Time.time;
            var heads = new List<Vector3>();
            if (MyHead(out var mine)) heads.Add(mine);
            var places = PhotonNetwork.InRoom ? Games.Places() : null;
            if (places != null) heads.AddRange(places.Values);
            foreach (var t in all)
            {
                if (t is TitanAI_Multi m && Mountain.Is(m)) continue;
                int id = t.GetInstanceID();
                var f = Of(t);
                var agent = Safe.Get<NavMeshAgent>(t, f[0]);
                Vector3 goal;
                if (f[3] != null)
                {
                    var q = Quarry(t);
                    if (q == null) { seen.Remove(id); continue; }
                    var na = Owner(q);
                    goal = na != null && places != null && places.TryGetValue(na.photonView.OwnerActorNr, out var theirs) ? theirs : q.position;
                }
                else { if (agent == null || !agent.isActiveAndEnabled) continue; goal = agent.destination; }
                int who = -1;
                for (int i = 0; i < heads.Count; i++) if (Flat(heads[i], goal) < 8f && (who < 0 || Flat(heads[i], goal) < Flat(heads[who], goal))) who = i;
                if (who < 0) { if (f[3] == null) seen.Remove(id); continue; }      // it does not go after a player
                if (!seen.TryGetValue(id, out float last) || Sees(t, heads[who])) { seen[id] = now; continue; }
                if (now - last < Forgets) continue;
                seen[id] = now - Forgets + 3f;
                if (f[3] != null)
                {
                    var pv = t.GetComponentInParent<PhotonView>();
                    if (pv != null && (t is CrawlerAIMulti ? canLoseCrawl : canLose)) pv.RPC(t is CrawlerAIMulti ? "CrawlLoseAggro_RPC" : "LoseAggro_RPC", RpcTarget.All);
                }
                else if (f[1] != null && f[2] != null && f[2].GetValue(t) is Transform path && path != null)      // alone: back to where it was going
                {
                    Safe.Set(t, f[1], path);
                    Watch(t, Mathf.Min(Vector3.Distance(t.transform.position, heads[who]), 70f));
                }
            }
            if (seen.Count > 300) seen.Clear();
        }

        private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        // ---- how fast they turn: bosses turn like a normal one ----

        private static FieldInfo fTurn;
        private static float turn = 60f;
        /// <summary>Degrees a second. Hard bosses are quicker.</summary>
        internal static float BossTurn => turn * (Frost.Hard ? 2.2f : 1f);

        private static void TurnTick(List<Component> all)
        {
            if (fTurn == null) fTurn = Safe.Field(typeof(TitanAI_Multi), "turnSpeed");
            float sum = 0f;
            int n = 0;
            foreach (var t in all)
                if (t is TitanAI_Multi m && !Mountain.Is(m) && !supers.ContainsKey(t.GetInstanceID())) { float v = Safe.Get(t, fTurn, 0f); if (v > 5f && v < 720f) { sum += v; n++; } }
            if (n > 0) turn = Mathf.Clamp(sum / n, 15f, 240f);
        }

        // ---- no new titans while there is a boss ----

        private static FieldInfo fMax, fMax1, fNow1;
        private static MethodInfo mMore1;
        private static bool alone;                             // alone with a boss
        private static int missed, theirsWas;                  // new ones that did not come because of it
        private static NetworkSceneController held;
        private static int maxWas;
        private static float bossSince;
        internal static bool Held => held != null || alone;

        private static bool BossHere()
        {
            if (Frost.Here || Spawner.BossUp) return true;
            var pm = PlayerManager.instance;                   // the game's own
            int theirs = pm == null ? 0 : (On(pm.armouredTitan) ? 1 : 0) + (On(pm.femaleTitan) ? 1 : 0) + (On(pm.warhammerTitan) ? 1 : 0);
            if (theirs == 0 && !PhotonNetwork.InRoom && (Object.FindObjectOfType<ArmouredTitanController>() != null || Object.FindObjectOfType<FemaleTitanController>() != null || Object.FindObjectOfType<WarhammerController>() != null)) theirs = 1;
            if (theirs > theirsWas) bossSince = Time.time;     // one more: it has its own five minutes
            theirsWas = theirs;
            if (theirs == 0) return false;
            return Time.time - bossSince < 330f;               // they leave after five minutes. One that is left over must not stop everything for good
        }

        private static bool On(GameObject g) => g != null && g.activeInHierarchy;

        /// <summary>Alone the game makes a new one after every kill. Those of a boss fight come afterwards.</summary>
        private static bool MorePrefix()
        {
            if (!alone || PhotonNetwork.InRoom) return true;
            missed++;
            return false;
        }

        private static void AloneTick()
        {
            alone = !PhotonNetwork.InRoom && BossHere();
            if (PhotonNetwork.InRoom) missed = 0;
            if (alone || missed <= 0 || mMore1 == null) return;
            missed--;
            var s = Object.FindObjectOfType<Scoring>();
            if (s != null && Safe.Get(s, fNow1, 0) < Safe.Get(s, fMax1, 12)) mMore1.Invoke(s, null);
        }

        private static void HoldTick()
        {
            AloneTick();
            if (fMax == null) return;
            bool want = Games.Host && BossHere();
            if (!want)
            {
                if (held != null) Safe.Set(held, fMax, maxWas);
                held = null;
                return;
            }
            var c = held != null ? held : Object.FindObjectOfType<NetworkSceneController>();
            if (c == null) return;
            int now = Safe.Get(c, fMax, 12);
            if (held == null || now != 0) maxWas = now > 0 ? now : 12;
            held = c;
            Safe.Set(c, fMax, 0);
        }

        // ---- the Super Abnormal ----

        private sealed class Super
        {
            internal Component T; internal NavMeshAgent Agent; internal PhotonView View;
            internal float Born, Run, NextLaugh, Dance, Danced, Side, Walk, Mad, Arms;
            internal int Id, Mode = -1; internal CrazyBody Body; internal Behaviour[] Looks; internal bool NoLooks; internal Vector3 Last; internal bool Fast, Told, Turns = true, Stopped, Off; internal Vector3 At; internal Quaternion Turn;
        }
        private static readonly Dictionary<int, Super> supers = new Dictionary<int, Super>();
        private static readonly HashSet<int> looked = new HashSet<int>();

        /// <summary>One of nine, by its number in the room: so everybody has the same ones.</summary>
        internal static bool IsSuper(Component t)
        {
            if (t == null || !(t is TitanAI_Multi) && !(t is TitanAI) || t is TitanAI_Multi m && Mountain.Is(m)) return false;
            int id = NumberOf(t);
            uint n = unchecked((uint)id);
            for (int i = 0; i < 2; i++) { n ^= n >> 16; n = unchecked(n * 0x45D9F3Bu); }      // well mixed: the numbers of one host are close together
            return id != 0 && (n ^ n >> 16) % 9 == 4;
        }

        private static int NumberOf(Component t)
        {
            var pv = t is TitanAI_Multi ? t.GetComponentInParent<PhotonView>() : null;
            return pv != null ? pv.ViewID : t is TitanAI ? Mathf.Abs(t.GetInstanceID() % 1000000) : 0;
        }

        /// <summary>The same clock for everybody in the room.</summary>
        private static double Clock => PhotonNetwork.InRoom ? (PhotonNetwork.ServerTimestamp & 0x7fffffff) / 1000.0 : Time.time;

        private static void FindSupers(List<Component> all)
        {
            foreach (var t in all)
            {
                int id = t.GetInstanceID();
                if (!looked.Add(id) || supers.ContainsKey(id) || !IsSuper(t)) continue;
                supers[id] = new Super { T = t, Agent = Safe.Get<NavMeshAgent>(t, Of(t)[0]), View = t.GetComponentInParent<PhotonView>(), Born = Time.time, NextLaugh = Time.time + 3f, Last = t.transform.position, Id = NumberOf(t) };
            }
            if (looked.Count > 600) looked.Clear();
        }

        private static void SuperTick(float dt)
        {
            if (supers.Count == 0) return;
            float now = Time.time;
            bool have = MyHead(out var head);
            List<int> gone = null;
            foreach (var kv in supers)
            {
                var s = kv.Value;
                bool boss = s.T is TitanAI_Multi b && Mountain.Is(b);      // that is only known a moment later
                if (s.T == null || boss || Plugin.Dead(s.T))
                {
                    if (boss) Free(s);
                    else if (s.T != null && s.Dance > 0f && !s.Off) s.T.transform.SetPositionAndRotation(s.At, s.Turn);      // it falls on the ground, and stays stopped
                    (gone ?? (gone = new List<int>())).Add(kv.Key);
                    continue;
                }
                float far = have ? Vector3.Distance(head, s.T.transform.position) : 1e9f;
                if (far < 130f && now > s.NextLaugh) { s.NextLaugh = now + Random.Range(5f, 11f); Sfx.Play("giggle", Eyes(s.T), 1f, 16f, Random.Range(0.75f, 1.25f)); }
                if (!s.Told && far < 95f && Sees(s.T, head)) { s.Told = true; Plugin.Show("SUPER ABNORMAL! It is completely mad"); }
                if (!PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient) Act(s, now, dt);      // the host moves them
                else if (s.Stopped || !s.Turns || s.Dance > 0f) { Free(s); s.Dance = 0f; }      // I am not the host any more
            }
            if (gone != null) foreach (int k in gone) supers.Remove(k);
        }

        private static void Free(Super s)
        {
            if (s.Agent == null) return;
            if (!s.Turns) s.Agent.updateRotation = true;
            s.Turns = true;
            if (s.Stopped && s.Agent.isActiveAndEnabled && s.Agent.isOnNavMesh) { s.Agent.isStopped = false; s.Stopped = false; }      // else as soon as that can be
        }

        private static void Act(Super s, float now, float dt)
        {
            var a = s.Agent;
            if (a == null) { s.Agent = Safe.Get<NavMeshAgent>(s.T, Of(s.T)[0]); return; }
            if (now - s.Born < 6f || !a.isActiveAndEnabled || !a.isOnNavMesh) { Free(s); s.Off = true; return; }      // the game sets it up first; and while it jumps or eats it is left alone
            var tr = s.T.transform;
            if (s.Dance > 0f)
            {
                if (s.Off) { s.At = tr.position; s.Turn = Quaternion.Euler(0f, tr.eulerAngles.y, 0f); }      // it goes on where it is now
                s.Off = false;
                if (now > s.Dance) { s.Dance = 0f; tr.SetPositionAndRotation(s.At, s.Turn); Free(s); return; }
                float left = s.Dance - now, beat = (now - (s.Dance - DanceFor)) * Mathf.PI / 0.44f, size = tr.lossyScale.y, soft = Mathf.Clamp01(left / 0.4f);
                a.isStopped = true; a.velocity = Vector3.zero; s.Stopped = true;
                tr.SetPositionAndRotation(s.At + s.Turn * Vector3.right * (Mathf.Sin(beat * 0.25f) * 0.5f * size * soft), s.Turn * Quaternion.Euler(0f, (Mathf.Sin(beat * 0.25f) * 50f + (left < 1.8f && left > 0.6f ? (1.8f - left) / 1.2f * 720f : 0f)) * soft, 0f));
                return;
            }
            s.Off = false;
            var f = Of(s.T);
            if (!s.Fast && f[4] != null && f[5] != null)       // much faster than the others
            {
                s.Fast = true;
                s.Run = Mathf.Max(Safe.Get(s.T, f[5], 5f), 3f) * 1.6f;
                Safe.Set(s.T, f[5], s.Run);
                Safe.Set(s.T, f[4], Safe.Get(s.T, f[4], 2f) * 1.8f);
                a.acceleration = Mathf.Max(a.acceleration, 24f);
                a.angularSpeed = Mathf.Max(a.angularSpeed, 160f);
            }
            if (a.speed <= 1.5f) { Free(s); s.Mode = -1; return; }      // it kneels, eats or can't see
            int mode = Crazy.Mode(s.Id, Clock, out _);
            if (mode != s.Mode)                                // something else, just like that
            {
                Free(s);
                s.Mode = mode;
                s.Side = Random.value < 0.5f ? -1f : 1f;
                if (mode == Crazy.Sprint || mode == Crazy.Spin || mode == Crazy.Gallop) Sfx.Play("giggle", Eyes(s.T), 1f, 20f, 1.35f);
            }
            var way = a.velocity;
            way.y = 0f;
            var ahead = way.sqrMagnitude > 0.5f ? Quaternion.LookRotation(way) : tr.rotation;
            a.speed = s.Run * (mode == Crazy.Sprint ? 2f : mode == Crazy.Gallop ? 1.6f : mode == Crazy.Puppet || mode == Crazy.Clutch ? 0.75f : 1f);
            switch (mode)
            {
                case Crazy.Freeze: a.isStopped = true; s.Stopped = true; break;      // stops dead and shivers
                case Crazy.Spin: Hands(s); tr.rotation *= Quaternion.Euler(0f, s.Side * 640f * dt, 0f); break;      // spins on while it runs
                case Crazy.Back: Hands(s); tr.rotation = Quaternion.RotateTowards(tr.rotation, ahead * Quaternion.Euler(0f, 180f, 0f), 520f * dt); break;      // backwards
                case Crazy.Crab: Hands(s); tr.rotation = Quaternion.RotateTowards(tr.rotation, ahead * Quaternion.Euler(0f, 90f * s.Side, 0f), 520f * dt); break;      // sideways
                case Crazy.Drunk: a.Move(ahead * Vector3.right * (Mathf.Sin(now * 2.3f) * s.Run * 0.8f * dt)); break;      // from side to side
            }
        }

        // ---- its body: everybody works it out, after the game has moved it ----

        private static readonly Dictionary<Type, FieldInfo[]> calm = new Dictionary<Type, FieldInfo[]>(), looks = new Dictionary<Type, FieldInfo[]>();
        private static FieldInfo[] Fields(Dictionary<Type, FieldInfo[]> all, Component t, params string[] names)
        {
            if (!all.TryGetValue(t.GetType(), out var f)) all[t.GetType()] = f = Array.ConvertAll(names, n => Safe.Field(t.GetType(), n));
            return f;
        }

        internal static void Late()
        {
            if (supers.Count == 0 || !MyHead(out var head)) return;
            float now = Time.time, dt = Mathf.Min(Time.deltaTime, 0.1f);
            foreach (var kv in supers)
            {
                var s = kv.Value;
                if (s.T == null || Plugin.Dead(s.T) || s.T is TitanAI_Multi m && Mountain.Is(m)) { if (s.T != null) Looks(s, false); continue; }
                var at = s.T.transform.position;
                float moved = Flat(at, s.Last), far = Vector3.Distance(at, head);
                s.Last = at;
                if (now - s.Born < 5f || far > 260f) continue;
                if (s.Body == null) s.Body = new CrazyBody(s.T);
                bool busy = false;                             // it eats, holds somebody, kneels or can't see: that is the game's
                foreach (var f in Fields(calm, s.T, "pickingUp", "kneeling", "eyesHit", "leftGrab", "rightGrab")) busy |= Safe.Get(s.T, f, false);
                bool grabs = Safe.Get(s.T, Fields(attack, s.T, "attacking")[0], false) || far < s.Body.Tall * 2.3f;      // so its hands still find you
                bool dances = now < s.Danced;
                s.Mad = Mathf.MoveTowards(s.Mad, busy && !dances ? 0f : 1f, dt * 4f);
                s.Arms = Mathf.MoveTowards(s.Arms, grabs && !dances ? 0.25f : 1f, dt * 4f);
                Looks(s, s.Mad > 0.5f && s.Arms > 0.5f);
                if (s.Mad <= 0f) continue;
                s.Walk += moved < s.Body.Tall * 2f ? Mathf.Max(moved * 2f * Mathf.PI / (2.6f * s.Body.Tall), dt * 2f) : 0f;
                Crazy c;
                if (dances) { float t = DanceFor - (s.Danced - now); c = Crazy.Pose(Crazy.Dance, t, s.Walk); }
                else
                {
                    double clock = Clock;
                    int mode = Crazy.Mode(s.Id, clock, out float since);
                    c = Crazy.Pose(mode, since, s.Walk);
                    if (since < 0.3f) { int before = Crazy.Mode(s.Id, clock - since - 0.01, out _); c = Crazy.Mix(Crazy.Pose(before, since + (float)Crazy.Slot, s.Walk), c, Mathf.SmoothStep(0f, 1f, since / 0.3f)); }
                }
                s.Body.Put(c, s.Mad, s.Mad * s.Arms);
            }
        }

        private static readonly Dictionary<Type, FieldInfo[]> attack = new Dictionary<Type, FieldInfo[]>();

        /// <summary>The game turns its head and its arms towards you after everything else. Not while it is mad.</summary>
        private static void Looks(Super s, bool off)
        {
            if (off)
            {
                if (s.Looks == null) s.Looks = Array.ConvertAll(Fields(looks, s.T, "headLook", "leftArmLook", "rightArmLook"), f => f != null ? f.GetValue(s.T) as Behaviour : null);
                if (s.NoLooks) return;
                s.NoLooks = true;
                for (int i = 0; i < s.Looks.Length; i++) if (s.Looks[i] != null && s.Looks[i].enabled) s.Looks[i].enabled = false; else s.Looks[i] = null;
            }
            else if (s.NoLooks)
            {
                foreach (var l in s.Looks) if (l != null) l.enabled = true;
                s.Looks = null;
                s.NoLooks = false;
            }
        }

        private static void Hands(Super s) { s.Agent.updateRotation = false; s.Turns = false; }

        // ---- it has killed somebody ----

        private const float DanceFor = 7.04f;                  // sixteen beats

        private static float nextAte;

        /// <summary>A titan has killed me.</summary>
        private static void Ate(Component t)
        {
            if (!IsSuper(t) || Time.time < nextAte) return;
            nextAte = Time.time + 3f;                          // I only die once
            if (Random.value > 0.6f) return;
            var pv = t.GetComponentInParent<PhotonView>();
            if (PhotonNetwork.InRoom && pv != null) Link.SendOwn("superdance", pv.ViewID);
            Dance(t);
        }

        private static void Dance(Component t)
        {
            if (!supers.TryGetValue(t.GetInstanceID(), out var s) || s.Dance > 0f || Time.time < s.Danced) return;
            Free(s);
            s.Danced = Time.time + DanceFor;
            s.At = t.transform.position; s.Turn = Quaternion.Euler(0f, t.transform.eulerAngles.y, 0f);
            s.NextLaugh = Time.time + 1.5f;
            Plugin.Show("The Super Abnormal dances!");
            if (!PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient) s.Dance = Time.time + DanceFor;
        }

        internal static bool Message(PunPlayer from, string what, object[] d)
        {
            if (what != "superdance") return false;
            if (d.Length < 2 || !(d[1] is int id) || !Link.Ready(from, "superdance", 5f)) return true;
            var pv = PhotonView.Find(id);
            var t = pv != null ? pv.GetComponentInChildren<TitanAI_Multi>() : null;
            if (t != null && IsSuper(t)) Dance(t);
            return true;
        }

        // ---- every frame ----

        internal static void Tick()
        {
            float now = Time.time;
            if (now > nextHold) { nextHold = now + 0.5f; HoldTick(); }      // first: if anything below goes wrong, new titans still come back
            SuperTick(Mathf.Min(Time.deltaTime, 0.1f));
            if (now > nextWait) { nextWait = now + 0.25f; WaitTick(); }
            if (now < nextLook) return;
            nextLook = now + 0.5f;
            var all = Plugin.Alive();
            FindSupers(all);
            TurnTick(all);
            if (!PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient) ChaseTick(all);
        }
    }
}
