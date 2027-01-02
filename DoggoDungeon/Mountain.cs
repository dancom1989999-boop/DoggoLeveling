// The Mountain Titan: one of the game's own titans, so old and so big that a forest grows on it. What grows on it is in art/mountain.txt.
// The host makes a normal titan with the game's own spawner and gives it its size, so it walks, looks, grabs and falls like every titan.
// Everyone with DoggoLeveling puts the forest on it, sees its attacks, and their own machine says whether they were hit.
// Four knots of roots protect it: cut those first, then its nape. The game's own one cut kill does not work on it.
using System.Collections.Generic;
using System.Reflection;
using AoQShared;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;
using PunPlayer = Photon.Realtime.Player;

namespace DoggoLeveling
{
    internal static class Mountain
    {
        private const int Nape = 4, RootHealth = 2000, NapeHealth = 10000;
        private const int Rocks = 0, Roots = 1, Thorns = 2, Call = 3, Knees = 4;
        private static readonly float[] Length = { 3.8f, 4.8f, 2.4f, 2.5f, 3.2f };

        // What grows where: the group in mountain.txt, the bone, and which spot it is (-1 = only to look at).
        private static readonly string[] Bones = { "Spine2", "Head", "LeftArm", "RightArm", "LeftForeArm", "RightForeArm", "LeftLeg", "RightLeg", "Neck" };
        private const string Groups = "bhuveerrK";
        private static readonly int[] Spots = { -1, -1, -1, -1, 0, 1, 2, 3, Nape };
        private static readonly Vector3 NapeAt = new Vector3(0f, 0.2f, -0.36f);      // on the neck, seen from its bone

        private static Pet look, thorn;
        private static FieldInfo fAgent, fAnim, fMesh, fWalk, fRun, fTurn;

        // The fight.
        private static int id;                           // the titan's number in the room, 0 = it is not here
        private static TitanAI_Multi titan;
        private static bool over, seen, placed, woke;
        private static float born, size = 8f, strength = 1f, heard, diedAt;
        private static readonly int[] health = new int[5];
        private static readonly HashSet<int> helped = new HashSet<int>();
        private static Vector3 place;
        private static float yaw, nextSlow, nextChase, nextAttack, nextTell, nextEyes;
        private static int lastAttack = -1;
        private static bool crowded;                     // someone is on it
        private static int goneId;                       // late messages must not bring it back
        private static float goneAt;

        // What I see.
        private static readonly GameObject[] parts = new GameObject[9];
        private static Transform hips, spine, head, neck;
        private static readonly Transform[] feet = new Transform[2];
        private static readonly bool[] lifted = new bool[2], had = new bool[5];
        private static GameObject bar;
        private static Transform barFill;
        private static int attack = -1, cues;
        private static float attackAt, nextBit, nextWarn;
        private static bool shown;
        private static AudioSource voice;
        private static string voiceName;
        private sealed class Burst { internal GameObject Go; internal float Born; }
        private static readonly List<Burst> bursts = new List<Burst>();

        // Me.
        private static float nextThrown;

        internal static bool Here => id != 0 && titan != null && !over;
        internal static Vector3 At => titan != null ? titan.transform.position : place;
        private static bool Rage => woke;
        private static int Most(int i) => Mathf.RoundToInt((i == Nape ? NapeHealth : RootHealth) * strength);
        private static int RootsLeft { get { int n = 0; for (int i = 0; i < Nape; i++) if (health[i] > 0) n++; return n; } }

        internal static void Init(Harmony h)
        {
            var l = Pets.Read(Pics.Lines("mountain.txt"));
            look = l.Length > 0 ? l[0] : null;
            thorn = new Pet { Id = "mountain_thorn", Name = "thorn", Moves = "walk" };
            thorn.Parts.Add(new Pet.Part { Shape = 'c', Group = 'b', At = new Vector3(0f, 3f, 0f), Size = new Vector3(0.55f, 3.4f, 0.55f), Colour = 0x7D5836 });
            var t = typeof(TitanAI_Multi);
            fAgent = Safe.Field(t, "agent"); fAnim = Safe.Field(t, "anim"); fMesh = Safe.Field(t, "titanMesh");
            fWalk = Safe.Field(t, "walkSpeed"); fRun = Safe.Field(t, "runSpeed"); fTurn = Safe.Field(t, "turnSpeed");
            var me = typeof(Mountain);
            Safe.Patch(h, Safe.Method(t, "SwordStrike"), prefix: Safe.Hook(me, nameof(StrikePrefix)));
            foreach (var n in new[] { "TitanKilled_RPC", "TitanKilledByBoss_RPC" }) Safe.Patch(h, Safe.Method(t, n), prefix: Safe.Hook(me, nameof(KilledPrefix)));
        }

        /// <summary>This titan is the boss.</summary>
        internal static bool Is(TitanAI_Multi t)
        {
            if (id == 0 || t == null) return false;
            if (titan != null) return t == titan;
            var pv = t.GetComponentInParent<PhotonView>();
            return pv != null && pv.ViewID == id;
        }

        // The game's own cuts do nothing to it, except in the eyes: then it stands still for a moment, like every titan.
        private static bool StrikePrefix(TitanAI_Multi __instance, int __1)
        {
            if (!Is(__instance)) return true;
            if (__1 == 3 && !over && Time.time > nextEyes)
            {
                nextEyes = Time.time + 20f;
                __instance.photonView.RPC("EyesHit_RPC", RpcTarget.All);
                Plugin.Show("Its eyes! It can't see for a moment");
            }
            return false;
        }

        /// <summary>It only dies when its health is gone, whoever says so.</summary>
        private static bool KilledPrefix(TitanAI_Multi __instance) => !Is(__instance) || over;

        internal static void Clear()                     // a new level: the objects are gone
        {
            id = 0;
            titan = null;
            bar = null;
            hips = spine = head = neck = null;
            for (int i = 0; i < parts.Length; i++) parts[i] = null;
            bursts.Clear();
            helped.Clear();
            attack = -1;
            over = false;
        }

        private static void Remove()
        {
            goneId = id;
            goneAt = Time.time;
            Sfx.Stop(voice, voiceName);
            foreach (var p in parts) if (p != null) Object.Destroy(p);
            if (bar != null) Object.Destroy(bar);
            var left = new List<Burst>(bursts);
            Clear();
            bursts.AddRange(left);                       // they go by themselves
        }

        // ---- the menu ----

        internal static string Status()
        {
            int n = RootsLeft;
            return "Mountain Titan: " + (n > 0 ? $"{n} of 4 knots of roots left: elbows and knees." : $"its nape is open! {health[Nape] * 100 / Mathf.Max(1, Most(Nape))}% health left.");
        }

        internal static void Summon(Vector3 where, float turn)
        {
            if (look == null) { Plugin.Say("mountain.txt is missing from the mod", true); return; }
            size = Plugin.Map == "Multi_CrystalCaves" ? 4.5f : 8f;
            var go = Spawner.Make("Normal", size);
            var t = go != null ? go.GetComponentInChildren<TitanAI_Multi>() : null;
            var pv = go != null ? go.GetComponentInChildren<PhotonView>() : null;
            if (t == null || pv == null) { Plugin.Say("The game refused to make a titan", true); return; }
            Start(pv.ViewID, 0f);
            titan = t;
            place = where;
            yaw = turn;
            strength = Frost.Size(1);
            for (int i = 0; i < health.Length; i++) { health[i] = Most(i); had[i] = true; }
            nextAttack = Time.time + 13f;
            nextTell = 0f;
            Link.Announce("The Mountain Titan is waking up! Cut the roots on its elbows and knees");
        }

        private static void Start(int view, float age)
        {
            Clear();
            Frost.AsMountain();
            id = view;
            born = Time.time - age;
            heard = Time.time;
            seen = placed = woke = shown = false;
            lastAttack = -1;
            nextSlow = nextChase = 0f;
            lifted[0] = lifted[1] = false;
        }

        internal static void Weaken(int percent)
        {
            if (!Games.Host || !Here) return;
            for (int i = 0; i < health.Length; i++) if (health[i] > 0) health[i] = Mathf.Max(1, health[i] * (100 - Mathf.Clamp(percent, 0, 99)) / 100);
            Tell();
            Plugin.Say($"The Mountain Titan lost {percent}% of its health");
        }

        internal static void Dismiss()
        {
            if (!Games.Host || id == 0) return;
            Link.SendOwn("mountgone");
            var go = titan != null ? titan.transform.root.gameObject : null;
            Remove();
            if (go != null) PhotonNetwork.Destroy(go);
        }

        // ---- the host ----

        private static void Lead()
        {
            float age = Time.time - born;
            var agent = Safe.Get<NavMeshAgent>(titan, fAgent);
            if (!placed && agent != null && agent.enabled)       // the game puts new titans at a place of its own: bring it to ours
            {
                placed = true;
                Vector3 to = NavMesh.SamplePosition(place, out var on, 80f, NavMesh.AllAreas) ? on.position : place;
                agent.Warp(to);
                titan.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            }
            if (Time.time > nextTell) Tell();
            if (Time.time > nextSlow)
            {
                nextSlow = Time.time + 0.4f;
                float now = Frost.Size(1);
                if (Mathf.Abs(now - strength) > 0.01f)           // someone came or left
                {
                    for (int i = 0; i < health.Length; i++) if (health[i] > 0) health[i] = Mathf.Max(1, Mathf.RoundToInt(health[i] * now / strength));
                    strength = now;
                }
                if (agent != null && placed)
                {
                    // Long legs, slow steps: the speed that belongs to its size and to how fast it moves its legs.
                    float speed = 5.5f * Pace * size / 2.25f;
                    Safe.Set(titan, fWalk, speed); Safe.Set(titan, fRun, speed); Safe.Set(titan, fTurn, Titans.BossTurn(Frost.HardOf(1)));
                    if (agent.speed > 1.5f) agent.speed = speed; // 0 or 1 = it kneels, eats, or can't see
                    if (agent.angularSpeed > 0f) agent.angularSpeed = Titans.BossTurn(Frost.HardOf(1));
                    agent.acceleration = 12f;
                }
                crowded = false;
                foreach (var kv in Games.Places()) if (spine != null && Vector3.Distance(kv.Value, spine.position) < size * 1.8f) crowded = true;
            }
            if (age > 9f && Time.time > nextChase) { nextChase = Time.time + 1.5f; Chase(); }
            if (attack >= 0 || Time.time < nextAttack || titan.playerPosTarget == null) return;
            int next = crowded && lastAttack != Thorns && Random.value < 0.65f ? Thorns : lastAttack == Rocks || lastAttack != Roots && Random.value < 0.5f ? Roots : Rocks;
            Order(next);
            nextAttack = Time.time + Length[next] + (Rage ? 1.2f : 3f);
        }

        private static float Pace => Rage ? 0.72f : 0.55f;

        /// <summary>It goes after whoever is closest, with the game's own message.</summary>
        private static void Chase()
        {
            NetworkAssign who = null;
            float near = 2000f;
            foreach (var na in Games.People())
            {
                if (na == null || na.photonView == null || na.groundPosition == null || !Frost.Sees(na.photonView.Owner) || !Games.HeadOf(na.photonView.OwnerActorNr, out var p) || Gym.Contains(p)) continue;
                float d = Vector3.Distance(p, titan.transform.position);
                if (d < near) { near = d; who = na; }
            }
            if (who == null) return;
            string body = who.gameObject.name, ground = who.groundPosition.name;
            if (who.photonView.IsMine) { body = PlayerManager.instance.playerString; ground = PlayerManager.instance.groundPosString; }
            var goal = GameObject.Find(body);
            if (goal == null || GameObject.Find(ground) == null || titan.playerPosTarget == goal.transform) return;
            titan.photonView.RPC("TargetDetected_RPC", RpcTarget.All, ground, body);
        }

        private static void Order(int what)
        {
            lastAttack = what;
            Link.SendOwn("mountatk", what);
            Begin(what);
        }

        private static void Tell()
        {
            nextTell = Time.time + 3f;
            heard = Time.time;
            Link.SendOwn("mount", id, (int[])health.Clone(), strength, Time.time - born, size, woke);
        }

        private static void Helpers(int count, string kind)
        {
            if (Titans.Hidden) return;                       // nobody who fights it would see them
            for (int i = 0; i < count && Plugin.Alive().Count < 8; i++) Spawner.Make(kind);
        }

        private static void Damage(int spot, int amount, int by)
        {
            if (!Here || spot < 0 || spot > Nape || health[spot] <= 0 || spot == Nape && RootsLeft > 0) return;
            helped.Add(by);
            health[spot] = Mathf.Max(0, health[spot] - Mathf.Max(1, amount));
            if (spot == Nape && !woke && health[Nape] < Most(Nape) / 2)
            {
                woke = true;                             // once
                health[Nape] = Mathf.Max(health[Nape], Most(Nape) * 2 / 5);
                health[0] = health[1] = Most(0) * 3 / 4;
                Tell();
                Order(Call);
                nextAttack = Time.time + Length[Call] + 0.5f;
                Helpers(3, "Abnormal");
                Link.Announce("Now it is really awake! The roots on its arms grew back");
                return;
            }
            Tell();
            if (health[spot] > 0) return;
            if (spot < Nape)
            {
                int left = RootsLeft;
                Link.Announce(left > 0 ? $"A knot of roots is cut! {left} left" : "Its nape is open! Climb up and cut it");
                if (spot > 1)                            // a knee: down it goes
                {
                    titan.photonView.RPC("Kneel_RPC", RpcTarget.All);
                    Order(Knees);
                    nextAttack = Time.time + 6f;
                }
                if (!woke) Helpers(1, "Normal");
                return;
            }
            Link.Announce("The Mountain Titan is beaten!");
            Link.SendOwn("mountdead");
            Die();
            titan.photonView.RPC("TitanKilled_RPC", RpcTarget.All);          // falls, and is gone ten seconds later: all the game's own
            TellNape();
            Progress.WonFrost("mountain", "Mountain Titan");      // the reward is for every player in the server, also those who never got a cut in
            Link.SendOwn("mountwin");
        }

        private static void Die()
        {
            over = true;
            diedAt = Time.time;
            attack = -1;
            cues = 0;
            for (int i = 0; i < health.Length; i++) health[i] = 0;
        }

        internal static bool Message(PunPlayer from, string what, object[] d)
        {
            if (!what.StartsWith("mount", System.StringComparison.Ordinal)) return false;
            if (what == "mounthit")
            {
                if (Games.Host && d.Length > 2 && d[1] is int spot && d[2] is int amount && Link.Few(from, "mounthit", 4, 0.4f)) Damage(spot, amount, from.ActorNumber);
                return true;
            }
            if (!from.IsMasterClient) return true;
            switch (what)
            {
                case "mount":
                    if (d.Length < 7 || !(d[1] is int view) || !(d[2] is int[] left) || !(d[3] is float strong) || !(d[4] is float age) || !(d[5] is float big) || !(d[6] is bool awake) || left.Length != health.Length || view <= 0) return true;
                    if (view == goneId && Time.time - goneAt < 30f || over) return true;
                    bool first = view != id;
                    if (first) { if (id != 0) Remove(); Start(view, Mathf.Clamp(age, 0f, 3600f)); placed = true; }       // the host has put it in its place, also if I am the host later
                    heard = Time.time;
                    size = Mathf.Clamp(big, 1f, 12f);
                    strength = Mathf.Clamp(strong, 0.5f, 20f);
                    woke = awake;
                    for (int i = 0; i < left.Length; i++) { health[i] = left[i]; if (first) had[i] = left[i] > 0; }
                    return true;
                case "mountatk":
                    if (Here && d.Length > 1 && d[1] is int kind && kind >= 0 && kind < Length.Length) Begin(kind);
                    return true;
                case "mountdead":
                    if (id != 0 && !over) Die();
                    return true;
                case "mountgone":
                    if (id != 0) Remove();
                    return true;
                case "mountwin":
                    if (Link.Ready(from, "mountwin", 4f)) { TellNape(); Progress.WonFrost("mountain", "Mountain Titan"); }
                    return true;
            }
            return true;
        }

        // ---- every frame ----

        internal static void Tick(float dt)
        {
            for (int i = bursts.Count - 1; i >= 0; i--)
            {
                var b = bursts[i];
                float since = Time.time - b.Born;
                if (b.Go == null || since > 0.9f) { if (b.Go != null) Object.Destroy(b.Go); bursts.RemoveAt(i); continue; }
                b.Go.transform.localScale = new Vector3(1f, Mathf.Max(0.02f, since < 0.12f ? since / 0.12f : Mathf.Clamp01((0.9f - since) / 0.35f)), 1f);
            }
            if (id == 0) return;
            if (!PhotonNetwork.InRoom) { Remove(); return; }
            if (titan == null)
            {
                var pv = seen ? null : PhotonView.Find(id);
                titan = pv != null ? pv.GetComponentInChildren<TitanAI_Multi>() : null;
                if (titan == null)
                {
                    if (!seen && Time.time - heard < 12f) return;        // on its way
                    if (Games.Host && !over) Link.SendOwn("mountgone");
                    Remove();
                    return;
                }
            }
            seen = true;
            if (!over && Games.Host) Lead();
            else if (!over && Time.time - heard > 12f) { Remove(); return; }
            var skin = Safe.Get<SkinnedMeshRenderer>(titan, fMesh);
            var pm = PlayerManager.instance;
            if (skin == null || pm == null || pm.centerEyeAnchor == null || !Dress()) return;
            bool visible = skin.enabled;
            if (visible && !shown)
            {
                shown = true;                            // its skin has the colour of old bark
                var m = skin.materials;
                if (m.Length > 0) m[0].color = Color.Lerp(m[0].color, new Color(0.5f, 0.56f, 0.38f), 0.5f);
                Speak("roar", 1f);
                for (int i = 0; i < 12; i++) Frost.Puff(At + Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * size, size, 1.4f);
                Sfx.Play("rumble", At, 1f, 60f, 0.7f);
            }
            for (int i = 0; i < parts.Length; i++)
            {
                bool want = visible && (Spots[i] < 0 || (Spots[i] == Nape ? RootsLeft > 0 : health[Spots[i]] > 0)) && !(over && Spots[i] >= 0);
                if (parts[i].activeSelf != want) parts[i].SetActive(want);
            }
            var anim = Safe.Get<Animator>(titan, fAnim);
            if (anim != null) anim.SetFloat("Multiplier", Pace);
            Vector3 me = pm.centerEyeAnchor.transform.position;
            Sfx.Follow(voice, voiceName, head.position);
            for (int i = 0; i < had.Length; i++)         // something was cut off
            {
                bool now = health[i] > 0;
                if (had[i] && !now && !over) { Vector3 p = Spot(i); Sfx.Play("break", p, 1f, 30f, 0.7f); Speak("pain", 1f); Frost.Shards(p, 14); Frost.Puff(p, size, 0.8f); }
                had[i] = now;
            }
            if (over) { Falling(); return; }
            Steps(me);
            Hang(me, visible && Time.time - born > 7f);
            Cut(pm);
            Attacking(me);
        }

        /// <summary>Puts the forest on its bones. False = not ready yet.</summary>
        private static bool Dress()
        {
            if (parts[0] != null) return true;
            var mat = Pets.Paint(look);
            if (mat == null) return false;
            var found = new Dictionary<string, Transform>();
            foreach (var t in titan.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("mixamorig:", System.StringComparison.Ordinal)) found[t.name.Substring(10)] = t;
            foreach (var n in Bones) if (!found.ContainsKey(n)) { Safe.WarnOnce("mountain", "titans have no " + n + " on this game version"); return false; }
            if (!found.TryGetValue("Hips", out hips) || !found.TryGetValue("LeftFoot", out feet[0]) || !found.TryGetValue("RightFoot", out feet[1])) return false;
            spine = found["Spine2"]; head = found["Head"]; neck = found["Neck"];
            for (int i = 0; i < Bones.Length; i++)
            {
                var o = new GameObject("DoggoLeveling_Mountain_" + Bones[i]);
                o.transform.SetParent(found[Bones[i]], false);
                if (Groups[i] == 'K') o.transform.localPosition = NapeAt;
                o.AddComponent<MeshFilter>().sharedMesh = Pets.Shape(look, Groups[i]);
                o.AddComponent<MeshRenderer>().sharedMaterial = mat;
                o.SetActive(false);
                parts[i] = o;
            }
            bar = Frost.Bar("6FB04E", out barFill);
            bar.transform.localScale = Vector3.one * 2.6f;
            return true;
        }

        private static void TellNape() { if (neck != null && titan != null) Extra.BossNape(Spot(Nape), titan.transform.position); }
        private static Vector3 Spot(int i) => i == Nape ? neck.TransformPoint(NapeAt) : parts[4 + i].transform.position;
        private static float Wide(int i) => size * (i == Nape ? 0.3f : i < 2 ? 0.32f : 0.42f);

        private static void Speak(string what, float loud)
        {
            Sfx.Stop(voice, voiceName);
            voiceName = what;
            voice = Sfx.Play(what, head != null ? head.position : At + Vector3.up * size * 7f, loud, 55f, 0.6f * Random.Range(0.95f, 1.05f));
        }

        /// <summary>Its feet: the ground shakes, and under one is no place to be.</summary>
        private static void Steps(Vector3 me)
        {
            float ground = At.y;
            for (int i = 0; i < 2; i++)
            {
                float up = (feet[i].position.y - ground) / size;         // about 0.36 when it stands on it
                Vector3 to = me - feet[i].position;
                to.y = 0f;
                if (up > 0.5f) lifted[i] = true;
                else if (lifted[i] && up < 0.42f)
                {
                    lifted[i] = false;
                    Vector3 foot = new Vector3(feet[i].position.x, ground, feet[i].position.z);
                    Sfx.Play("step", foot, 1f, 38f, 0.55f * Random.Range(0.92f, 1.06f));
                    for (int j = 0; j < 7; j++) Frost.Cloud(foot + Vector3.up, Quaternion.Euler(0f, j * 51f, 0f) * Vector3.forward * 9f, 0.9f, 2f, 5f);
                    if (to.magnitude < size * 0.42f && me.y < ground + size * 0.5f) Frost.HurtMe();
                    if (to.magnitude < 45f && me.y < ground + 4f) Buzz(1f - to.magnitude / 50f);
                }
            }
            if (buzzEnds > 0f && Time.time > buzzEnds) { buzzEnds = 0f; Shake(0f); }
        }

        private static float buzzEnds;
        private static void Buzz(float much) { buzzEnds = Time.time + 0.18f; Shake(much * 0.7f); }
        private static void Shake(float much)
        {
            OVRInput.SetControllerVibration(0.3f, much, OVRInput.Controller.RTouch);
            OVRInput.SetControllerVibration(0.3f, much, OVRInput.Controller.LTouch);
        }

        private static void Hang(Vector3 me, bool want)
        {
            if (bar.activeSelf != want) bar.SetActive(want);
            Vector3 p = head.position + Vector3.up * size * 2f;
            bar.transform.SetPositionAndRotation(p, Quaternion.LookRotation(p - me));
            int now = 0, most = 0;
            for (int i = 0; i < health.Length; i++) { now += health[i]; most += Most(i); }
            Frost.Left = now / (float)Mathf.Max(1, most);
            barFill.localScale = new Vector3(Mathf.Clamp(Frost.Left, 0.001f, 1f), 1f, 1f);
        }

        /// <summary>The game makes it fall. This is the noise and the dust.</summary>
        private static void Falling()
        {
            float since = Time.time - diedAt;
            if (bar != null && bar.activeSelf) bar.SetActive(false);
            if ((cues & 1) == 0) { cues |= 1; Speak("death", 1f); Frost.Shards(neck.position, 16); if (buzzEnds > 0f) { buzzEnds = 0f; Shake(0f); } }
            if ((cues & 2) == 0 && since > 0.6f && (spine.position.y - At.y < size * 1.6f || since > 5f))
            {
                cues |= 2;
                Sfx.Play("slam", spine.position, 1f, 70f, 0.5f);
                Sfx.Play("rumble", spine.position, 1f, 60f, 0.6f);
                for (int i = 0; i < 14; i++) Frost.Cloud(Vector3.Lerp(feet[0].position, head.position, i / 13f), Random.insideUnitSphere * 9f + Vector3.up * 3f, 1.6f, 4f, 12f);
                Frost.Shards(spine.position, 16);
            }
            if (since > 4f && Time.time > nextBit) { nextBit = Time.time + 0.12f; Frost.Cloud(Vector3.Lerp(hips.position, head.position, Random.value) + Random.insideUnitSphere * size * 0.6f, Vector3.up * 7f, 1.8f, 3f, 9f); }     // steam
            if (since > 14f) Remove();
        }

        // ---- hurting it ----

        /// <summary>The place nearest to here that can be hurt now, or -1.</summary>
        private static int Find(Vector3 p, float reach)
        {
            if (!Here || neck == null || parts[0] == null || !shown) return -1;
            int best = -1;
            bool open = RootsLeft == 0;
            for (int i = 0; i <= Nape; i++)
            {
                if (health[i] <= 0 || (i == Nape) != open) continue;
                float d = Vector3.Distance(p, Spot(i)) - Wide(i);
                if (d < reach) { reach = d; best = i; }
            }
            return best;
        }

        private static void Hurt(int spot, Vector3 p, int amount, bool blade = false)
        {
            Frost.Puff(p, 1.6f, 0.35f);
            Frost.Shards(p, 3);
            if (!blade) Plugin.Show((spot == Nape ? "Nape hit! " : "Roots hit! ") + amount);
            Sfx.Play("tink", p, 0.9f, 6f, 0.62f * Random.Range(0.9f, 1.15f));
            if (Games.Host) Damage(spot, amount, PhotonNetwork.LocalPlayer.ActorNumber); else Link.SendOwn("mounthit", spot, amount);
        }

        private static void Cut(PlayerManager pm)
        {
            for (int h = 0; h < 2; h++)
            {
                if (!Cuts.Edge(pm, h, out var edge)) continue;
                int spot = -1;
                var p = edge[4];
                foreach (var q in edge) if (spot < 0) { spot = Find(q, 0.6f); p = q; }
                if (spot < 0 || !Cuts.In(Cuts.Who.Mountain, h)) continue;
                int force = Cuts.Force(h);
                Cuts.Done(pm, h, force, spot == Nape ? Cuts.Weak : Cuts.Armour);
                Hurt(spot, p, force, true);
            }
        }

        /// <summary>The weak spot that can be hit now and is closest to where I point.</summary>
        internal static bool Aim(Vector3 start, Vector3 dir, float far, out Vector3 found)
        {
            found = Vector3.zero;
            if (!Here || neck == null || parts[0] == null || !shown) return false;
            bool open = RootsLeft == 0, any = false;
            float least = 0.8f;
            for (int i = 0; i <= Nape; i++)
            {
                if (health[i] <= 0 || (i == Nape) != open) continue;
                Vector3 p = Spot(i), way = p - start;
                if (way.magnitude > far || Vector3.Dot(way.normalized, dir) < least) continue;
                least = Vector3.Dot(way.normalized, dir);
                found = p;
                any = true;
            }
            return any;
        }

        /// <summary>My boomerang or thunder spear came by here.</summary>
        internal static void Thrown(Vector3 p, float reach, int amount)
        {
            if (Time.time < nextThrown) return;
            int spot = Find(p, reach);
            if (spot < 0) return;
            nextThrown = Time.time + 0.4f;
            Hurt(spot, p, amount);
        }

        // ---- its attacks ----

        private static void Begin(int what)
        {
            attack = what;
            attackAt = Time.time;
            cues = 0;
        }

        private static bool Cue(int number, float when)
        {
            if (Time.time - attackAt < when || (cues & 1 << number) != 0) return false;
            cues |= 1 << number;
            return true;
        }

        private static void Attacking(Vector3 me)
        {
            if (attack < 0) return;
            float since = Time.time - attackAt;
            bool close = !Gym.Inside && Vector3.Distance(me, At) < 260f;
            Vector3 back = spine.TransformPoint(new Vector3(0f, 0.1f, -0.7f));
            if (attack == Rocks)                         // it shakes, and boulders come off its back
            {
                if (Cue(0, 0.1f)) Speak("roar", 1f);
                if (Cue(1, 0.6f)) Sfx.Play("break", back, 1f, 40f, 0.6f);
                if (since > 0.5f && since < 3f && Time.time > nextBit) { nextBit = Time.time + 0.1f; Frost.Shards(back + Random.insideUnitSphere * size * 0.6f, 2); Frost.Cloud(back, Vector3.up * 22f + Random.insideUnitSphere * 8f, 0.8f, 2f, 6f); }
                if (close && since > 0.8f && since < 3.4f && Time.time > nextWarn)
                {
                    nextWarn = Time.time + (Rage ? 0.17f : 0.26f);
                    // Around me, and now and then right where I am. The others see their own around them.
                    Vector2 off = Random.value < 0.3f ? Vector2.zero : Random.insideUnitCircle * 16f;
                    Vector3 p = new Vector3(me.x + off.x, At.y, me.z + off.y);
                    p.y = Frost.Ground(p, At.y);
                    Frost.Boulder(p, 1f);
                }
            }
            else if (attack == Roots)                    // its roots come up wherever you stand
            {
                if (Cue(0, 0.05f)) Speak("growl", 1f);
                if (close && Cue(1, 0.3f)) { Sfx.Play("rumble", new Vector3(me.x, At.y, me.z), 0.9f, 20f, 0.9f); Plugin.Show("Roots! Keep moving"); }
                if (close && since > 0.5f && since < 4.1f && Time.time > nextWarn)
                {
                    nextWarn = Time.time + (Rage ? 0.5f : 0.75f);
                    Vector3 p = new Vector3(me.x, At.y, me.z);
                    p.y = Frost.Ground(p, At.y);
                    for (int i = 0; i < 5; i++)
                    {
                        Vector3 q = i == 0 ? p : p + Quaternion.Euler(0f, i * 90f + 45f * Random.value, 0f) * Vector3.forward * 3f;
                        Frost.Puff(q, 3f, 0.65f);        // the earth moves first
                        Frost.Root(q, 0.65f);
                    }
                }
            }
            else if (attack == Thorns)                   // the sap lights up, then thorns shoot out: let go of it in time
            {
                if (Cue(0, 0.02f)) Sfx.Play("charge", back, 1f, 45f, 0.8f);
                bool on = Vector3.Distance(me, back) < size * 1.7f;
                if (on && Cue(1, 0.05f)) Plugin.Show("The sap lights up! Get off it!");
                float swell = since < 1.35f ? 1f + 0.16f * Mathf.Sin(since * 22f) * since : 1f;
                for (int i = 0; i < Nape; i++) parts[4 + i].transform.localScale = Vector3.one * swell;
                if (Cue(2, 1.4f))
                {
                    Sfx.Play("spikes", back, 1f, 45f, 0.75f);
                    Spray(back, size * 0.55f, 16);
                    bool hit = Vector3.Distance(me, back) < size * 1.15f;
                    for (int i = 0; i < Nape; i++)
                    {
                        if (health[i] <= 0) continue;
                        Spray(Spot(i), size * 0.3f, 8);
                        hit |= Vector3.Distance(me, Spot(i)) < size * 0.3f + 5.5f;
                    }
                    if (hit) Frost.HurtMe();
                }
            }
            else if (attack == Call) { if (Cue(0, 0.05f)) Speak("roar", 1f); if (Cue(1, 0.3f)) for (int i = 0; i < 10; i++) Frost.Cloud(head.position, Random.onUnitSphere * 26f, 0.8f, 3f, 8f); }
            else                                         // down on its knees: a ring runs out over the ground
            {
                bool down = since > 0.3f && hips.position.y - At.y < size * 3.2f;
                if (down || since > 2.4f)
                    if (Cue(0, 0f))
                    {
                        Vector3 p = new Vector3(hips.position.x, At.y, hips.position.z);
                        Sfx.Play("slam", p, 1f, 60f, 0.55f);
                        Frost.Ring(p);
                        Ruins.Smash(p + Vector3.up * 2f, 16f, 6);
                    }
            }
            if (since > Length[attack]) attack = -1;
        }

        private static void Spray(Vector3 where, float from, int count)
        {
            for (int i = 0; i < count && bursts.Count < 70; i++)
            {
                var g = Frost.Thing(thorn);
                if (g == null) return;
                Vector3 way = Random.onUnitSphere;
                g.transform.SetPositionAndRotation(where + way * from, Quaternion.FromToRotation(Vector3.up, way));
                g.transform.localScale = new Vector3(1f, 0.02f, 1f);
                bursts.Add(new Burst { Go = g, Born = Time.time });
            }
        }
    }
}
