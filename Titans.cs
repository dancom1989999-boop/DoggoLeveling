// The game's own titans. They have to see you before they come after you, and they lose you when they have not seen you for a while.
// While there is a boss, players with this mod don't see them, and can't be seen, caught or killed by them; for everybody else they
// go on as always. The host can switch them off, all of them or only the mad ones. And one of twenty is a Super Abnormal: an abnormal that has gone mad (how it moves: Crazy.cs).
// The same as titans.c of the Quest version.
using System;
using System.Collections.Generic;
using System.Reflection;
using AoQShared;
using BepInEx.Configuration;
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
            foreach (var t in new[] { typeof(TitanAI_Multi), typeof(CrawlerAIMulti) }) Safe.Patch(h, Safe.Method(t, "GainAggro"), prefix: Safe.Hook(me, nameof(GainPrefix)));
            Come = Plugin.Cfg.Bind("Titans", "TitansCome", true, "The game makes new titans. Counts in the servers you host, and alone.");
            Mad = Plugin.Cfg.Bind("Titans", "SuperAbnormals", true, "One of twenty titans is a Super Abnormal. Counts in the servers you host, and alone.");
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
            ghosts.Clear(); Hidden = false;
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
                if (Hidden && (__0 == Killed || __0 == 7 || __0 == 8 || __0 == Noticed && !Many(__instance)) && !(__instance is TitanAI_Multi boss && Mountain.Is(boss))) return false;      // it is not there for me: 7 and 8 are its hands
                if (__0 == Killed) Ate(__instance);
                if (__0 != Noticed || Many(__instance)) return true;      // in a server this is the host being told about anybody: GainPrefix has looked already
                if (telling || __instance == null || !MyHead(out var head) || Sees(__instance, head)) return true;
                Watch(__instance, Vector3.Distance(__instance.transform.position, head));
                return false;
            }
            catch (Exception e) { Safe.WarnOnce("sight", "what titans see: " + e.Message); return true; }
        }

        private static bool Many(Component t) => t is TitanAI_Multi || t is CrawlerAIMulti;

        /// <summary>In a server: I came near one, and my game is about to tell the others that it is after me.</summary>
        private static bool GainPrefix(Component __instance)
        {
            try
            {
                if (telling || __instance == null || __instance is TitanAI_Multi m && Mountain.Is(m)) return true;
                if (Hidden) return false;
                if (!MyHead(out var head) || Sees(__instance, head)) return true;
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
                if (Hidden || q == null || !MyHead(out var head) || !Me(q, head) || Sees(__instance, head)) return;
                Watch(__instance, Mathf.Min(Vector3.Distance(__instance.transform.position, head), 70f));      // it lost me, but I am still near
            }
            catch (Exception e) { Safe.WarnOnce("sight", "what titans see: " + e.Message); }
        }

        private static void WaitTick()
        {
            if (Hidden) waits.Clear();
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
                    if (w.T is TitanAI_Multi a) a.GainAggro();
                    else if (w.T is CrawlerAIMulti b) b.GainAggro();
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

        // ---- while there is a boss, titans are not there for me ----

        /// <summary>One titan, and what of it I have switched off: only on my own machine, everybody else sees it as before.</summary>
        private sealed class Ghost
        {
            internal Component T; internal float Next, NextLose;
            internal readonly HashSet<Renderer> Skins = new HashSet<Renderer>(); internal readonly HashSet<Collider> Solid = new HashSet<Collider>(); internal readonly HashSet<AudioSource> Loud = new HashSet<AudioSource>();
        }
        private static readonly Dictionary<int, Ghost> ghosts = new Dictionary<int, Ghost>();
        private static float nextGhost;
        /// <summary>Titans can't see, catch or kill me now, and I can't see or cut them.</summary>
        internal static bool Hidden { get; private set; }

        private static void GhostTick()
        {
            bool want = BossHere() && !Games.TitansWanted;
            if (want && !Hidden && StaticVariables.grabbed) return;      // first it is over with the one that holds me
            if (!want)
            {
                if (!Hidden) return;
                Hidden = false;
                foreach (var g in ghosts.Values) Back(g);
                ghosts.Clear();
                return;
            }
            if (!Hidden) { Hidden = true; waits.Clear(); }
            foreach (var t in Plugin.Alive())
            {
                int id = t.GetInstanceID();
                bool have = ghosts.TryGetValue(id, out var g);
                if (t is TitanAI_Multi m && Mountain.Is(m)) { if (have) { Back(g); ghosts.Remove(id); } continue; }      // that one is the boss
                if (!have) ghosts[id] = g = new Ghost { T = t };
                if (Time.time > g.Next) { g.Next = Time.time + (have ? 2.5f : 0.8f) + Random.value * 0.5f; Vanish(g); }
                Forget(g);
            }
        }

        private static void Vanish(Ghost g)
        {
            var pv = g.T.GetComponentInParent<PhotonView>();
            var root = pv != null ? pv.gameObject : g.T.gameObject;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) if (!r.forceRenderingOff) { r.forceRenderingOff = true; g.Skins.Add(r); }
            foreach (var a in root.GetComponentsInChildren<AudioSource>(true)) if (!a.mute) { a.mute = true; g.Loud.Add(a); }
            foreach (var c in root.GetComponentsInChildren<Collider>(true))
            {
                if (!c.enabled || c.isTrigger && Zone(c)) continue;      // the host's zones also decide what it does to players without the mod
                var body = c.attachedRigidbody;
                if (body != null && !body.isKinematic && body.useGravity) continue;      // or it falls through the ground
                c.enabled = false;
                g.Solid.Add(c);
            }
        }

        /// <summary>Part of a titan that is not there for me now.</summary>
        internal static bool Ghostly(Collider c)
        {
            if (!Hidden || c == null) return false;
            var t = c.GetComponentInParent<TitanAI_Multi>();
            return t != null ? !Mountain.Is(t) : c.GetComponentInParent<CrawlerAIMulti>() != null || c.GetComponentInParent<TitanAI>() != null || c.GetComponentInParent<CrawlerAI>() != null;
        }

        private static bool Zone(Collider c) => c.GetComponent<TitanTrigger_Multi>() != null || c.GetComponent<CrawlerTriggersMulti>() != null || c.GetComponent<TitanTrigger>() != null || c.GetComponent<CrawlerTriggers>() != null;

        private static void Back(Ghost g)
        {
            foreach (var r in g.Skins) if (r != null) r.forceRenderingOff = false;
            foreach (var a in g.Loud) if (a != null) a.mute = false;
            foreach (var c in g.Solid) if (c != null) c.enabled = true;
        }

        /// <summary>If it is after me, it loses me.</summary>
        private static void Forget(Ghost g)
        {
            if (Time.time < g.NextLose || !MyHead(out var head)) return;
            var t = g.T;
            var f = Of(t);
            if (f[3] != null)
            {
                var q = Quarry(t);
                if (q == null || !Me(q, head)) return;
                g.NextLose = Time.time + 3f;
                var pv = t.GetComponentInParent<PhotonView>();
                if (pv != null && (t is CrawlerAIMulti ? canLoseCrawl : canLose)) pv.RPC(t is CrawlerAIMulti ? "CrawlLoseAggro_RPC" : "LoseAggro_RPC", RpcTarget.All);
                return;
            }
            var agent = Safe.Get<NavMeshAgent>(t, f[0]);
            if (agent == null || !agent.isActiveAndEnabled || Flat(head, agent.destination) > 8f || f[1] == null || f[2] == null || !(f[2].GetValue(t) is Transform path) || path == null) return;
            g.NextLose = Time.time + 1f;
            Safe.Set(t, f[1], path);
        }

        // ---- the host can switch them off ----

        internal static ConfigEntry<bool> Come, Mad;
        private const string ComeKey = "dgNoTitans", MadKey = "dgNoSuper";
        private static bool TheirRoom => PhotonNetwork.InRoom && !PhotonNetwork.IsMasterClient;
        private static bool Off(string key) => Link.Room(key) is bool b && b;
        internal static bool ComeNow => TheirRoom ? !Off(ComeKey) : Come == null || Come.Value;
        internal static bool MadNow => TheirRoom ? !Off(MadKey) : Mad == null || Mad.Value;
        private static void TellOff(string key, bool off) { if (Off(key) != off) PhotonNetwork.CurrentRoom.SetCustomProperties(new ExitGames.Client.Photon.Hashtable { { key, off } }); }

        private static FieldInfo fMax, fMax1, fNow1;
        private static MethodInfo mMore1;
        private static bool alone;                             // alone, and they are switched off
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

        /// <summary>Alone the game makes a new one after every kill. Those that did not come do so when titans are switched on again.</summary>
        private static bool MorePrefix()
        {
            if (!alone || PhotonNetwork.InRoom) return true;
            missed++;
            return false;
        }

        private static void AloneTick()
        {
            alone = !PhotonNetwork.InRoom && !ComeNow;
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
            bool want = Games.Host && !ComeNow;
            if (Games.Host) { TellOff(ComeKey, !ComeNow); TellOff(MadKey, !MadNow); }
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
            internal float Born, Run, NextLaugh, Dance, Danced, Side, Walk, Stride, Mad, Arms, Pace, SetTo, Turning, Eats, Ate = -99f;      // since when it holds somebody, and since when it chews
            internal bool Scary, Then, Holds, Paced; internal int Hand, Sang = -1; internal readonly Crazy Now = new Crazy(), Speed = new Crazy();      // Then: it dances afterwards. Holds: it is me
            internal int Id, Mode = -1; internal CrazyBody Body; internal Behaviour[] Looks; internal bool NoLooks; internal Vector3 Last; internal bool Fast, Turns = true, Stopped, Off; internal Vector3 At; internal Quaternion Turn;
        }
        private static readonly Dictionary<int, Super> supers = new Dictionary<int, Super>();
        private static readonly HashSet<int> looked = new HashSet<int>();

        /// <summary>One of twenty, by its number in the room: so everybody has the same ones.</summary>
        internal static bool IsSuper(Component t) => IsSuper(t, out _);

        /// <summary>scary: only every fifth of them has the face.</summary>
        private static bool IsSuper(Component t, out bool scary)
        {
            scary = false;
            if (t == null || !(t is TitanAI_Multi) && !(t is TitanAI) || t is TitanAI_Multi m && Mountain.Is(m)) return false;
            if (!MadNow && !supers.ContainsKey(t.GetInstanceID())) return false;
            int id = NumberOf(t);
            uint n = unchecked((uint)id);
            for (int i = 0; i < 2; i++) { n ^= n >> 16; n = unchecked(n * 0x45D9F3Bu); }      // well mixed: the numbers of one host are close together
            n ^= n >> 16;
            scary = id != 0 && n % 20 == 4 && n / 20 % 5 == 2;
            return id != 0 && n % 20 == 4;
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
                if (!looked.Add(id) || supers.ContainsKey(id) || !IsSuper(t, out bool scary)) continue;
                supers[id] = new Super { T = t, Agent = Safe.Get<NavMeshAgent>(t, Of(t)[0]), View = t.GetComponentInParent<PhotonView>(), Born = Time.time, NextLaugh = Time.time + Random.Range(8f, 40f), Scary = scary, Last = t.transform.position, Id = NumberOf(t) };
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
                if (far < 90f && now > s.NextLaugh && !Hidden) { s.NextLaugh = now + Random.Range(35f, 80f); Sfx.Play("giggle", Eyes(s.T), 0.9f, 14f, Random.Range(0.7f, 1f)); }
                if (s.Body == null && now - s.Born > 0.8f && far < 260f && (!s.Scary || FaceReady(s, now))) s.Body = new CrazyBody(s.T, Body(s.T), s.Scary);
                if (s.Then && now > s.Ate + Chews) { s.Then = false; Dance(s); }
                if (!PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient) Act(s, now, dt);      // the host moves them
                else if (s.Stopped || !s.Turns || s.Paced || s.Dance > 0f) { Free(s); s.Dance = 0f; }      // I am not the host any more
            }
            if (gone != null) foreach (int k in gone) supers.Remove(k);
        }

        private static float nextFace;
        /// <summary>Its face needs colours that may not be there yet. If they don't come, it goes without.</summary>
        private static bool FaceReady(Super s, float now)
        {
            if (now > s.Born + 15f) { s.Scary = false; return true; }
            if (now < nextFace) return false;
            nextFace = now + 0.5f;
            return CrazyBody.FaceReady;
        }

        private static void Free(Super s)
        {
            if (s.Agent == null) return;
            if (!s.Turns) s.Agent.updateRotation = true;
            s.Turns = true;
            if (s.Stopped && s.Agent.isActiveAndEnabled && s.Agent.isOnNavMesh) { s.Agent.isStopped = false; s.Stopped = false; }      // else as soon as that can be
            if (s.Paced && s.T != null)                        // it runs when it is after somebody, else it walks. If the game has changed its speed already, that stays
            {
                var f = Of(s.T);
                if (Mathf.Abs(s.Agent.speed - s.SetTo) < 0.001f) s.Agent.speed = f[4] == null || Safe.Get(s.T, Fields(attack, s.T, "attacking")[0], true) ? Mathf.Max(s.Run, 2f) : Safe.Get(s.T, f[4], 2f);
            }
            s.Paced = false;
        }

        private static void Act(Super s, float now, float dt)
        {
            var a = s.Agent;
            if (a == null) { s.Agent = Safe.Get<NavMeshAgent>(s.T, Of(s.T)[0]); return; }
            if (now - s.Born < 6f || !a.isActiveAndEnabled || !a.isOnNavMesh) { Free(s); s.Off = true; return; }      // the game sets it up first; and while it jumps or eats it is left alone
            var tr = s.T.transform;
            if (now < s.Ate + Chews || s.Eats > 0f && now < s.Eats + 8f)      // it stands still for that
            {
                Hands(s);
                if (a.speed > 1.5f) { a.isStopped = true; s.Stopped = true; }
                s.Mode = -1;
                return;
            }
            if (s.Dance > 0f)
            {
                if (s.Off) { s.At = tr.position; s.Turn = Quaternion.Euler(0f, tr.eulerAngles.y, 0f); }      // it goes on where it is now
                s.Off = false;
                if (now > s.Dance) { s.Dance = 0f; tr.SetPositionAndRotation(s.At, s.Turn); Free(s); return; }
                float left = s.Dance - now, beat = (now - (s.Dance - DanceFor)) * Mathf.PI / Crazy.Beat, size = tr.lossyScale.y, soft = Mathf.Clamp01(left / 0.4f);
                a.isStopped = true; a.velocity = Vector3.zero; s.Stopped = true;
                tr.SetPositionAndRotation(s.At + s.Turn * Vector3.right * (Mathf.Sin(beat * 0.25f) * 0.5f * size * soft), s.Turn * Quaternion.Euler(0f, (Mathf.Sin(beat * 0.25f) * 50f + (left < 2.2f ? Mathf.SmoothStep(0f, 360f, (2.2f - left) / 1.7f) : 0f)) * soft, 0f));
                return;
            }
            s.Off = false;
            var f = Of(s.T);
            if (!s.Fast && f[4] != null && f[5] != null)       // a bit faster than the others
            {
                s.Fast = true;
                s.Run = Mathf.Max(Safe.Get(s.T, f[5], 5f), 3f) * 1.25f;
                Safe.Set(s.T, f[5], s.Run);
                Safe.Set(s.T, f[4], Safe.Get(s.T, f[4], 2f) * 1.3f);
                a.acceleration = Mathf.Max(a.acceleration, 24f);
                a.angularSpeed = Mathf.Max(a.angularSpeed, 160f);
            }
            if (a.speed <= 1.5f && !(s.Paced && Mathf.Abs(a.speed - s.SetTo) < 0.001f)) { s.Paced = false; Free(s); s.Mode = -1; return; }      // it kneels, eats or can't see
            int mode = Crazy.Mode(s.Id, Clock, out float since);
            if (mode != s.Mode)                                // something else
            {
                if (s.Mode < 0) s.Pace = a.speed;
                if (mode == Crazy.Plain) Free(s);
                else if (!s.Turns && (mode == Crazy.Sprint || mode == Crazy.Gallop || mode == Crazy.Stalk || mode == Crazy.Flail || mode == Crazy.Clutch || mode == Crazy.Drunk || mode == Crazy.Puppet)) { a.updateRotation = true; s.Turns = true; }
                s.Mode = mode; s.Turning = 0f;
                s.Side = Random.value < 0.5f ? -1f : 1f;
            }
            if (mode == Crazy.Plain) return;                   // a titan like the others: the game's own way
            var way = a.velocity;
            way.y = 0f;
            float mine = tr.eulerAngles.y, ahead = way.sqrMagnitude > 0.5f ? Quaternion.LookRotation(way).eulerAngles.y : mine, to = mine, most = 0f;
            bool still = mode == Crazy.Freeze || mode == Crazy.Stare || mode == Crazy.Loom;
            float fast = still ? 0f : s.Run * (mode == Crazy.Sprint ? 1.6f : mode == Crazy.Gallop ? 1.45f : mode == Crazy.Stalk ? 0.4f : mode == Crazy.Puppet || mode == Crazy.Clutch || mode == Crazy.Drunk ? 0.8f : 1f);
            s.Pace += (fast - s.Pace) * (1f - Mathf.Exp(-3f * dt));      // it speeds up and slows down, it never jumps from one to the other
            bool halt = still && s.Pace < 0.8f;
            if (halt != s.Stopped) { a.isStopped = halt; s.Stopped = halt; }
            a.speed = s.SetTo = Mathf.Max(s.Pace, 0.5f); s.Paced = true;
            switch (mode)
            {
                case Crazy.Spin: Hands(s); tr.rotation *= Quaternion.Euler(0f, s.Side * 400f * Mathf.SmoothStep(0f, 1f, since / 1.2f) * Mathf.SmoothStep(0f, 1f, (Crazy.Slot - since) / 1.2f) * dt, 0f); break;      // spins on while it runs
                case Crazy.Back: Hands(s); to = ahead + 180f; most = 240f; break;            // backwards
                case Crazy.Crab: Hands(s); to = ahead + 90f * s.Side; most = 240f; break;    // sideways
                case Crazy.Stare: case Crazy.Loom:                                           // it turns slowly with you
                    var q = Quarry(s.T);
                    if (q != null) { Hands(s); var d = q.position - tr.position; to = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; most = 90f; }
                    break;
            }
            if (most > 0f)
            {
                s.Turning += (Mathf.Clamp(Mathf.DeltaAngle(mine, to) * 4f, -most, most) - s.Turning) * (1f - Mathf.Exp(-6f * dt));
                tr.rotation = Quaternion.Euler(0f, mine + s.Turning * dt, 0f);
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
                if (s.T == null) continue;
                if (Plugin.Dead(s.T)) { s.NoLooks = false; s.Looks = null; continue; }      // the game has switched them off itself
                if (s.T is TitanAI_Multi m && Mountain.Is(m)) { Looks(s, false); continue; }
                var at = s.T.transform.position;
                float moved = Flat(at, s.Last), far = Vector3.Distance(at, head);
                s.Last = at;
                if (s.Body == null || !s.Body.Ready || far > 260f) continue;
                s.Body.Stretch();
                var hold = Fields(grab, s.T, "leftGrab", "rightGrab");
                bool left = Safe.Get(s.T, hold[0], false), right = Safe.Get(s.T, hold[1], false);
                if ((left || right) && s.Eats <= 0f && now > s.Ate + 2f) { s.Holds = true; Meal(s, left ? 0 : 1); }      // it has got me
                if (s.Holds && s.Eats > 0f && !left && !right) Meal(s, 4);
                if (s.Holds && s.Eats > 0f && now > s.Eats + 7f)      // its hand never got to its mouth: then it is over like this
                {
                    s.Holds = false;
                    if (s.T is TitanAI_Multi x) x.TriggerDetected(Killed); else if (s.T is TitanAI y) y.TriggerDetected(Killed);
                }
                if (s.Eats > 0f && now > s.Eats + 9f) { s.Eats = 0f; s.Holds = false; }
                if (now - s.Born < 5f) continue;
                double clock = Clock;
                int mode = Crazy.Mode(s.Id, clock, out float since);
                bool busy = false, dances = now < s.Danced, holds = s.Eats > 0f, chews = now < s.Ate + Chews, own = dances || holds || chews, quiet = mode == Crazy.Stare || mode == Crazy.Stalk || mode == Crazy.Loom;
                foreach (var f in Fields(calm, s.T, "pickingUp", "kneeling", "eyesHit")) busy |= Safe.Get(s.T, f, false);      // it reaches down, kneels or can't see: that is the game's
                bool grabs = Safe.Get(s.T, Fields(attack, s.T, "attacking")[0], false) || far < s.Body.Tall * 2.3f;      // so its hands still find you, and you its nape
                float want = holds ? now < s.Eats + Eating ? 1f : 0f : own ? 1f : busy || mode == Crazy.Plain ? 0f : grabs && !quiet ? 0.55f : 1f;
                s.Mad = Mathf.MoveTowards(s.Mad, want, dt);
                s.Arms = Mathf.MoveTowards(s.Arms, grabs && !own ? 0.25f : 1f, dt * 2.5f);
                Looks(s, s.Mad > 0.5f && s.Arms > 0.5f);
                if (dt <= 0f) continue;
                if (moved < s.Body.Tall * 2f) s.Stride += (moved / dt - s.Stride) * (1f - Mathf.Exp(-8f * dt));      // others see it move in small jerks: its legs don't
                if (s.Mad <= 0f) { s.Body.Jaw(0.1f); s.Body.Began = false; continue; }
                s.Walk = (s.Walk + Mathf.Max(s.Stride * 2f * Mathf.PI / (2.6f * s.Body.Tall), 1.2f) * dt) % (200f * Mathf.PI);
                Crazy c;
                if (chews) c = Crazy.Pose(Crazy.Chew, now - s.Ate, s.Walk, s.Hand);
                else if (holds) c = Crazy.Pose(Crazy.Eat, now - s.Eats, s.Walk, s.Hand);
                else if (dances) c = Crazy.Pose(Crazy.Dance, DanceFor - (s.Danced - now), s.Walk, 0);
                else
                {
                    c = Crazy.Pose(mode, since, s.Walk, 0);
                    if (since < 1.1f) { int before = Crazy.Mode(s.Id, clock - since - 0.01, out _); if (before != Crazy.Plain) c = Crazy.Mix(Crazy.Pose(before, since + Crazy.Slot, s.Walk, 0), c, Mathf.SmoothStep(0f, 1f, since / 1.1f)); }
                    if (quiet && s.Sang != mode && far < 70f && !Hidden) { s.Sang = mode; if (since < 1.5f && Random.value < 0.67f) Sfx.Play("rattle", Eyes(s.T), 1f, 14f, mode == Crazy.Loom ? 0.75f : Random.Range(0.9f, 1.1f)); }
                    else if (!quiet) s.Sang = -1;
                }
                if (c.Look > 0f)                               // everybody sees it look at him
                {
                    var d = (head - s.Body.HeadAt).normalized;
                    float side = Mathf.Clamp(Mathf.DeltaAngle(s.T.transform.eulerAngles.y, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg), -85f, 85f), down = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) * Mathf.Rad2Deg, -50f, 65f);
                    c.Head.x = Mathf.Lerp(c.Head.x, c.Head.x * 0.2f + down, c.Look); c.Head.y = Mathf.Lerp(c.Head.y, side, c.Look); c.Chest.y += side * 0.25f * c.Look;
                }
                if (!s.Body.Began) { s.Now.Set(c); s.Speed.Set(new Crazy()); }
                s.Now.Follow(s.Speed, c, dt);
                float soft = Mathf.SmoothStep(0f, 1f, s.Mad);
                s.Body.Put(s.Now, soft, soft * Mathf.SmoothStep(0f, 1f, s.Arms), s.Hand, dt);
                s.Body.Jaw(s.Now.Jaw * soft);
            }
        }

        private static readonly Dictionary<Type, FieldInfo[]> grab = new Dictionary<Type, FieldInfo[]>();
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

        private const float DanceFor = 12f * Crazy.Beat, Eating = 4.6f, Chews = 4.2f;      // Eating: so long it may take until somebody is in its mouth

        private static float nextAte;

        /// <summary>A titan has killed me.</summary>
        private static void Ate(Component t)
        {
            if (!IsSuper(t) || Time.time < nextAte) return;
            nextAte = Time.time + 3f;                          // I only die once
            if (supers.TryGetValue(t.GetInstanceID(), out var s) && s.Eats > 0f) Meal(s, Random.value < 0.75f ? 2 : 3);
        }

        /// <summary>It has got me (0 in its left hand, 1 in the right one), it has eaten me (2, 3 and then it dances), or it let me go (4).</summary>
        private static void Meal(Super s, int what)
        {
            if (PhotonNetwork.InRoom && s.View != null) Link.SendOwn("supereat", s.View.ViewID, what);
            Seen(s, what);
        }

        private static void Seen(Super s, int what)
        {
            if (what < 2) { s.Eats = Time.time; s.Hand = what; s.Danced = 0f; s.Ate = -99f; s.Then = false; if (s.Dance > 0f) { s.Dance = 0f; Free(s); } return; }
            if (what < 4 && s.Eats > 0f) { s.Ate = Time.time; s.Then = what == 3; Sfx.Play("bite", Eyes(s.T), 1f, 22f, 0.85f); }
            s.Eats = 0f; s.Holds = false;
        }

        private static void Dance(Super s)
        {
            var t = s.T;
            if (s.Dance > 0f || Time.time < s.Danced) return;
            Free(s);
            s.Danced = Time.time + DanceFor;
            s.At = t.transform.position; s.Turn = Quaternion.Euler(0f, t.transform.eulerAngles.y, 0f);
            if (!PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient) s.Dance = Time.time + DanceFor;
        }

        internal static bool Message(PunPlayer from, string what, object[] d)
        {
            if (what != "supereat") return false;
            if (d.Length < 3 || !(d[1] is int id) || !(d[2] is int how) || how < 0 || how > 4 || !Link.Ready(from, "supereat" + how, 1f)) return true;
            var pv = PhotonView.Find(id);
            var t = pv != null ? pv.GetComponentInChildren<TitanAI_Multi>() : null;
            if (t != null && supers.TryGetValue(t.GetInstanceID(), out var s)) Seen(s, how);
            return true;
        }

        // ---- every frame ----

        internal static void Tick()
        {
            float now = Time.time;
            if (now > nextHold) { nextHold = now + 0.5f; HoldTick(); }      // first: if anything below goes wrong, new titans still come back
            if (now > nextGhost) { nextGhost = now + 0.25f; GhostTick(); }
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
