// Titans and bosses for the games in Games.cs. Only the host of a room can make them, the same way the game does,
// so everyone sees them, with or without this mod.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using AoQShared;
using HarmonyLib;
using Photon.Pun;
using Prefabs.WarhammerTitan.Scripts;
using UnityEngine;

namespace DoggoLeveling
{
    internal static class Spawner
    {
        private const string TitanPrefab = "AbnormalTitan_Multi", CrawlerPrefab = "CrawlerTitanMulti";
        internal static readonly string[] BossNames = { "Armored", "Female", "Warhammer" };

        private static bool inSpawner;
        private static readonly Dictionary<int, bool> forced = new Dictionary<int, bool>();       // titan -> abnormal or not
        private static readonly List<KeyValuePair<GameObject, float>> toSize = new List<KeyValuePair<GameObject, float>>();
        private static float sizeAt;
        private static readonly List<KeyValuePair<GameObject, Vector3>> toPlace = new List<KeyValuePair<GameObject, Vector3>>();      // titans to bring to a place of ours
        private static readonly Dictionary<int, float> placeUntil = new Dictionary<int, float>();
        private static readonly FieldInfo fTitanAgent = Safe.Field(typeof(TitanAI_Multi), "agent");
        private static readonly Dictionary<GameObject, float> bosses = new Dictionary<GameObject, float>();      // when they leave

        /// <summary>The game's own spawner makes only these for now: "Crawler", "Abnormal" or null for everything.</summary>
        internal static string Only;

        internal static void Init(Harmony h)
        {
            var me = typeof(Spawner);
            MethodInfo step = null;
            foreach (var t in typeof(NetworkSceneController).GetNestedTypes(BindingFlags.NonPublic | BindingFlags.Public))
                if (t.Name.StartsWith("<TitanSpawnCR>", StringComparison.Ordinal)) step = AccessTools.Method(t, "MoveNext");
            Safe.Patch(h, step, prefix: Safe.Hook(me, nameof(StepPrefix)), finalizer: Safe.Hook(me, nameof(StepFinalizer)));
            Safe.Patch(h, Safe.Method(typeof(PhotonNetwork), "Instantiate", new[] { typeof(string), typeof(Vector3), typeof(Quaternion), typeof(byte), typeof(object[]) }),
                prefix: Safe.Hook(me, nameof(MakePrefix)), postfix: Safe.Hook(me, nameof(MakePostfix)));
            var start = Safe.Hook(me, nameof(StartCode));
            start.priority = Priority.Last;              // after mods that look for the untouched code
            Safe.Patch(h, Safe.Method(typeof(TitanAI_Multi), "Start"), transpiler: start);
            foreach (var t in new[] { typeof(LeftSwordVibration), typeof(RightSwordVibration) })
                Safe.Patch(h, Safe.Method(t, "OnTriggerEnter"), prefix: Safe.Hook(me, nameof(SwordPrefix)));
        }

        internal static void Clear() { forced.Clear(); toSize.Clear(); toPace.Clear(); toPlace.Clear(); placeUntil.Clear(); bosses.Clear(); leaving.Clear(); Only = null; }

        // ---- the game's own spawner ----

        private static void StepPrefix() => inSpawner = true;
        private static Exception StepFinalizer(Exception __exception) { inSpawner = false; return __exception; }

        private static bool MakePrefix(ref string __0, ref Vector3 __1)
        {
            if (!inSpawner) return true;
            if (Games.OwnSpawns) return false;           // waves and boss rush make every titan themselves
            if (TownMap.OldTitansNow && !Games.Running)       // the map of the old game: the big-mouth titans of then, for everyone in the server
            {
                if (!TownMap.OldTitan(out var at)) return false;
                __0 = "NetworkTitan"; __1 = at;
                return true;
            }
            if (Only != null) __0 = Only == "Crawler" ? CrawlerPrefab : TitanPrefab;
            return true;
        }

        private static void MakePostfix(GameObject __result)
        {
            if (inSpawner && __result != null && Only == "Abnormal") forced[__result.GetInstanceID()] = true;
        }

        // TitanAI_Multi.Start rolls "spawnGround" and "abnormal". Ours goes right before they are stored.
        private static IEnumerable<CodeInstruction> StartCode(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            bool done = false;
            for (int i = 0; i < code.Count; i++)
            {
                if (code[i].opcode != OpCodes.Stfld || !(code[i].operand is FieldInfo f)) continue;
                string filter = f.Name == "spawnGround" ? nameof(Ground) : f.Name == "abnormal" && !done ? nameof(Abnormal) : null;
                if (filter == null) continue;
                done |= f.Name == "abnormal";
                var self = new CodeInstruction(OpCodes.Ldarg_0);
                self.labels.AddRange(code[i].labels);
                code[i].labels.Clear();
                code.Insert(i, self);
                code.Insert(i + 1, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Spawner), filter)));
                i += 2;
            }
            if (!done) Safe.WarnOnce("abnormal", "abnormal roll not found: games can't choose between normals and abnormals on this build");
            return code;
        }

        public static bool Abnormal(bool rolled, TitanAI_Multi self) =>
            self != null && forced.TryGetValue(self.transform.root.gameObject.GetInstanceID(), out bool a) ? a : !Smile.Could(self) && (rolled || Titans.IsSuper(self));

        /// <summary>False = it drops from the sky.</summary>
        public static bool Ground(bool rolled, TitanAI_Multi self) => Mountain.Is(self) || rolled && !(Games.FromSky && Plugin.Map != "Multi_CrystalCaves");

        // ---- titans ----

        /// <summary>"Normal", "Abnormal" or "Crawler". Size 0 = the game's own.</summary>
        internal static GameObject Make(string kind, float size = 0f)
        {
            if (!Games.Host) return null;
            var go = PhotonNetwork.Instantiate(kind == "Crawler" ? CrawlerPrefab : TitanPrefab, Vector3.zero, Quaternion.Euler(0f, UnityEngine.Random.Range(0, 360), 0f), 0);
            if (go == null) return null;
            if (kind != "Crawler") forced[go.GetInstanceID()] = kind == "Abnormal";
            if (size > 0f) { toSize.Add(new KeyValuePair<GameObject, float>(go, size)); sizeAt = Time.time + 1f; }
            return go;
        }

        private static readonly List<KeyValuePair<GameObject, float>> toPace = new List<KeyValuePair<GameObject, float>>();
        private static float paceAt;
        /// <summary>This one walks and runs so many times as fast. The host moves the titans, so everybody sees it.</summary>
        internal static void Quicker(GameObject go, float by) { if (go == null || by <= 1.001f) return; toPace.Add(new KeyValuePair<GameObject, float>(go, by)); paceAt = Time.time + 1f; }

        /// <summary>A titan the game makes always starts at one of the game's own places. This one is brought to ours as soon as it can walk.</summary>
        internal static GameObject MakeAt(string kind, float size, Vector3 at)
        {
            var go = Make(kind, size);
            if (go != null) { toPlace.Add(new KeyValuePair<GameObject, Vector3>(go, at)); placeUntil[go.GetInstanceID()] = Time.time + 8f; }
            return go;
        }

        /// <summary>Every frame, for the host.</summary>
        internal static void PlaceTick()
        {
            for (int i = toPlace.Count - 1; i >= 0; i--)
            {
                var go = toPlace[i].Key;
                var t = go != null ? go.transform.root.GetComponentInChildren<TitanAI_Multi>(true) : null;
                var agent = t != null ? Safe.Get<UnityEngine.AI.NavMeshAgent>(t, fTitanAgent) : null;
                bool late = go == null || !placeUntil.TryGetValue(go.GetInstanceID(), out float until) || Time.time > until;
                if (agent != null && agent.enabled)
                {
                    Vector3 at = toPlace[i].Value;
                    if (UnityEngine.AI.NavMesh.SamplePosition(at, out var on, 40f, UnityEngine.AI.NavMesh.AllAreas)) at = on.position;
                    agent.Warp(at);
                    t.transform.rotation = Quaternion.identity;
                }
                else if (!late) continue;
                if (go != null) placeUntil.Remove(go.GetInstanceID());
                toPlace.RemoveAt(i);
            }
        }

        // ---- titans that leave together with the boss who made them ----

        private sealed class Leaver { internal int Id; internal float At; internal bool Told; }
        private static readonly List<Leaver> leaving = new List<Leaver>();

        /// <summary>The number of a titan in this server: everybody knows it by that one. 0 = none.</summary>
        internal static int IdOf(GameObject go) { var t = go != null ? go.transform.root.GetComponentInChildren<TitanAI_Multi>(true) : null; return t != null && t.photonView != null ? t.photonView.ViewID : 0; }
        private static TitanAI_Multi ById(int id) { var v = id > 0 ? PhotonView.Find(id) : null; return v != null ? v.GetComponent<TitanAI_Multi>() : null; }
        internal static bool Lives(int id) { var t = ById(id); return t != null && !Plugin.Dead(t); }

        /// <summary>These titans fall over, one after the other, the way the game's bosses kill titans: everyone sees it, with or without this mod.
        /// Everyone with the mod calls this. The host lets them fall, and the one who made a titan takes it away: Photon lets nobody else do that.</summary>
        internal static void Leave(int[] ids)
        {
            float at = Time.time + 0.5f;
            foreach (int id in ids)
            {
                if (id <= 0 || leaving.Exists(l => l.Id == id)) continue;
                leaving.Add(new Leaver { Id = id, At = at });
                at += 0.4f;
            }
        }

        /// <summary>Every frame. At most one titan is told in one frame.</summary>
        internal static void LeaveTick()
        {
            if (leaving.Count == 0) return;
            if (!PhotonNetwork.InRoom) { leaving.Clear(); return; }
            for (int i = leaving.Count - 1; i >= 0; i--)
            {
                var l = leaving[i];
                if (Time.time < l.At) continue;
                var t = ById(l.Id);
                if (t == null || Time.time > l.At + 20f) { leaving.RemoveAt(i); continue; }
                if (Games.Host && !Plugin.Dead(t)) { if (!l.Told) { l.Told = true; t.KilledByBoss(); return; } }      // also when I am the host only since now
                else if (Time.time > l.At + 9.5f && t.photonView.IsMine) { leaving.RemoveAt(i); PhotonNetwork.Destroy(t.gameObject); return; }      // the game does it after ten seconds, but only when the host has made it
            }
        }

        private static Component Titan(GameObject go)
        {
            var t = go.transform.root.GetComponentInChildren<TitanAI_Multi>();
            return t != null ? (Component)t : go.transform.root.GetComponentInChildren<CrawlerAIMulti>();
        }

        internal static bool Gone(GameObject go)
        {
            if (go == null) return true;
            var t = Titan(go);
            return t != null && Plugin.Dead(t);
        }

        /// <summary>Everyone sees the size: it is the game's own message.</summary>
        internal static void SetSize(GameObject go, float size)
        {
            var t = go != null ? Titan(go) : null;
            var pv = t != null ? t.GetComponentInParent<PhotonView>() : null;
            if (pv != null) pv.RPC("ChangeScale_RPC", RpcTarget.AllBuffered, Vector3.one * size);
        }

        // ---- bosses ----

        internal static int BossCount
        {
            get
            {
                foreach (var g in new List<GameObject>(bosses.Keys)) if (g == null) bosses.Remove(g);
                return bosses.Count;
            }
        }

        /// <summary>One of ours that has not been sent away. What is left of it after that must not count for ever.</summary>
        internal static bool BossUp { get { foreach (var kv in bosses) if (kv.Key != null && kv.Value < float.MaxValue) return true; return false; } }

        private static string beast;
        private static bool looked;

        /// <summary>The game's own Beast Titan for multiplayer, or null: the public 0.5.0 has none.</summary>
        internal static string Beast
        {
            get
            {
                if (looked) return beast;
                looked = true;
                foreach (var n in new[] { "BeastMulti", "BeastTitanMulti", "BeastTitan_Multi", "networkBeastTitan", "NetworkBeastTitan", "BeastTitan" })
                {
                    var g = Resources.Load<GameObject>(n);
                    if (g != null && g.GetComponentInChildren<PhotonView>(true) != null) { beast = n; break; }
                }
                return beast;
            }
        }

        internal static void CallBeast()
        {
            var pm = PlayerManager.instance;
            if (pm == null || !Games.Host || Beast == null) { Plugin.Say(Beast == null ? "This version of the game has no Beast Titan" : "Host a room first", true); return; }
            var go = PhotonNetwork.Instantiate(Beast, pm.bossSpawn != null ? pm.bossSpawn.position : Vector3.zero, Quaternion.identity, 0);
            if (go != null) { bosses[go] = Time.time + 300f; Link.Announce("The Beast Titan is here!"); }
        }

        /// <summary>Null = done, otherwise why not.</summary>
        internal static string Boss(int kind)
        {
            var pm = PlayerManager.instance;
            if (pm == null || !Games.Host) return "Host a room first";
            string prefab = kind == 0 ? "networkArmouredTitan" : kind == 1 ? "FemaleMulti" : "WarhammerMulti";
            Transform at = kind == 0 ? pm.armouredSpawn : kind == 1 ? null : pm.bossSpawn;       // the Female always starts at zero
            if (Resources.Load<GameObject>(prefab) == null) return $"The {BossNames[kind]} Titan is not in this game build";
            var go = PhotonNetwork.Instantiate(prefab, at != null ? at.position : Vector3.zero, at != null ? at.rotation : Quaternion.identity, 0);
            if (go == null) return "The game refused to make a boss";
            bosses[go] = Time.time + 300f;               // like the game's own bosses
            FillSlots();
            return null;
        }

        internal static void DismissBosses()
        {
            foreach (var g in bosses.Keys) if (g != null) try { Dismiss(g); } catch (Exception e) { Safe.WarnOnce("dismiss", "sending a boss of the game away: " + e.Message); }      // one that can't go must not keep the game from ending
            bosses.Clear();
        }

        private static void Dismiss(GameObject go)
        {
            var a = go.GetComponentInChildren<NetworkArmouredTitanController>();
            var f = go.GetComponentInChildren<FemaleControllerMulti>();
            var w = go.GetComponentInChildren<WarhammerController>();
            if (a != null) a.DismissArmoured();
            else if (f != null) f.DismissFemale();
            else if (w != null) w.DismissWarhammer();
            else PhotonNetwork.Destroy(go);
        }

        internal static void SlowTick()
        {
            if (!PhotonNetwork.InRoom) return;
            FillSlots();
            if (toSize.Count > 0 && Time.time > sizeAt)
            {
                foreach (var kv in toSize) SetSize(kv.Key, kv.Value);
                toSize.Clear();
            }
            if (toPace.Count > 0 && Time.time > paceAt)              // after the game has rolled its own speed for it
            {
                foreach (var kv in toPace) { var t = kv.Key != null ? Titan(kv.Key) : null; if (t != null) Titans.Quicker(t, kv.Value); }
                toPace.Clear();
            }
            foreach (var g in new List<GameObject>(bosses.Keys))
                if (g != null && Time.time > bosses[g]) { bosses[g] = float.MaxValue; Dismiss(g); }
        }

        /// <summary>The game remembers one boss of each kind. When that one is gone, point it at one that is still here.</summary>
        private static void FillSlots()
        {
            var pm = PlayerManager.instance;
            if (pm == null) return;
            if (pm.armouredTitan == null)
            {
                var a = Lists.One<NetworkArmouredTitanController>(1f);
                if (a != null) pm.armouredTitan = a.gameObject;
            }
            if (pm.femaleTitan == null)
            {
                var f = Lists.One<FemaleControllerMulti>(1f);
                if (f != null) pm.femaleTitan = f.transform.root.gameObject;
            }
            if (pm.warhammerTitan != null) return;
            var w = Lists.One<WarhammerController>(1f);
            if (w == null) return;
            pm.warhammerTitan = w.transform.root.gameObject;
            if (!PhotonNetwork.IsMasterClient) return;
            // Players without the mod can only hurt the Warhammer their game knows about.
            foreach (var g in Resources.FindObjectsOfTypeAll<NetworkFlareGun>())
                if (g != null && g.gameObject.scene.IsValid() && g.photonView != null && g.photonView.IsMine) { g.photonView.RPC("AssignWarhammer_RPC", RpcTarget.AllBuffered); return; }
        }

        // The game only lets a sword hurt the Warhammer it saw first.
        private static void SwordPrefix(Component __instance, Collider __0)
        {
            try
            {
                if (__0 == null || !PhotonNetwork.InRoom) return;
                var root = __0.transform.root;
                var w = root.childCount > 0 ? root.GetChild(0).GetComponent<WarhammerController>() : null;
                if (w == null) return;
                PlayerManager.instance.warhammerTitan = root.gameObject;
                Safe.Set(__instance, Safe.Field(__instance.GetType(), "_warhammerController"), w);
            }
            catch (Exception e) { Safe.WarnOnce("sword", "Warhammer hit check: " + e.Message); }
        }
    }
}
