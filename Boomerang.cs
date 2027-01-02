// The boomerang: bought once with coins. Throws a blade that flies out, cuts napes on the way, and comes back.
// Other players with DoggoLeveling see it fly.
using System;
using System.Collections.Generic;
using AoQShared;
using BepInEx.Configuration;
using Photon.Pun;
using UnityEngine;

namespace DoggoLeveling
{
    internal static class Boomerang
    {
        internal const int Cost = Worth.Boomerang;
        private const float Flight = 1.6f, Reach = 45f, Cut = 3.5f, Wait = 3f;

        internal static ConfigEntry<bool> On;
        internal static Buttons Use;
        private static float next;

        private sealed class Throw
        {
            public GameObject Go;
            public Vector3 From, Dir;
            public float Age, Far = Reach, Wide = Cut;
            public int Hits;
            public int By;
            public bool Mine, Seeks, Dungeon;
            public Dictionary<Component, Transform> Targets;    // titans not cut yet, with their nape
        }
        private static readonly List<Throw> flying = new List<Throw>();

        internal static bool Owned => Progress.Get("own_boomerang") == 1;

        internal static void Init()
        {
            var c = Plugin.Cfg;
            On = c.Bind("Boomerang", "Enabled", true, "Use the boomerang once you own it.");
            Use = new Buttons("Boomerang", "Y", "Left stick click");
        }

        internal static void Buy()
        {
            if (Owned || !Progress.Spend(Cost)) return;
            Progress.Unlock("own_boomerang");      // its award follows with the next kill or save
            Plugin.Say("The boomerang is yours! Throw it with " + Use);
        }

        internal static void Clear() => flying.Clear();      // the objects go with the level

        internal static void Tick()
        {
            var pm = PlayerManager.instance;
            Transform hand = pm != null ? pm.rightHandAnchor : null;
            bool pressed = Use.Pressed() && Owned && On.Value;
            if (pressed && Link.Locked) { Link.SayLocked(); pressed = false; }
            if (pressed && hand != null && Time.time > next && !StaticVariables.grabbed && !StaticVariables.killed)
            {
                next = Time.time + Wait - 0.3f * Progress.Perk("boomwait");
                FairPlay.Shot("the boomerang");
                if (FairPlay.Counts || !FairPlay.Whole) return;          // it only flies when its kills don't count
                Launch(hand.position, hand.forward, true);
                if (PhotonNetwork.InRoom && flying.Count > 0)
                {
                    var t = flying[flying.Count - 1];    // the others see it fly as far as mine, and to what it is going to bend to
                    var way = t.Dir;
                    float far = t.Far;
                    if (t.Dungeon ? DoggoLeveling.Dungeon.Aim(t.From, t.Dir, 17f, out var goal) : Frost.Aim(t.From, t.Dir, t.Far * 1.1f, out goal)) { way = (goal - t.From).normalized; far = (goal - t.From).magnitude; }
                    Link.SendThrow(t.From, way, far);
                }
            }
            for (int i = flying.Count - 1; i >= 0; i--)
                if (!Fly(flying[i], hand)) { if (flying[i].Go != null) UnityEngine.Object.Destroy(flying[i].Go); flying.RemoveAt(i); }
        }

        /// <summary>Someone else's throw is only a picture here: their own game does the cutting.</summary>
        internal static void Seen(int by, Vector3 from, Vector3 dir, float far)
        {
            int n = flying.Count;
            Launch(from, dir, false);
            if (flying.Count > n) { flying[n].By = by; flying[n].Far = far > 1f && far < 120f ? far : Reach; }
        }

        internal static void Launch(Vector3 from, Vector3 dir, bool mine)
        {
            if (flying.Count > 20) return;
            var t = new Throw { From = from, Dir = dir.normalized, Mine = mine, Go = Shape(PrimitiveType.Cube, mine ? new Color(0.8f, 0.9f, 1f) : new Color(1f, 0.85f, 0.5f)) };
            t.Go.name = "DoggoLeveling_Boomerang";
            t.Go.transform.localScale = new Vector3(0.08f, 0.02f, 1.2f);
            t.Go.transform.position = from;
            if (mine)
            {
                t.Far *= 1f + 0.1f * Progress.Perk("boomfar");
                t.Wide *= 1f + 0.1f * Progress.Perk("boomwide");
                t.Dungeon = DoggoLeveling.Dungeon.Fight;
                if (t.Dungeon) t.Far = 16f;              // the room is not bigger
                t.Targets = new Dictionary<Component, Transform>();
                foreach (var titan in Plugin.Alive()) t.Targets[titan] = Nape(titan);
            }
            flying.Add(t);
        }

        private static bool Fly(Throw t, Transform hand)
        {
            // On the way out it bends to a weak spot of a boss, or to a monster of the dungeon, and turns around there.
            var goal = Vector3.zero;
            if (t.Mine && t.Age < Flight * 0.45f && (t.Dungeon ? DoggoLeveling.Dungeon.Aim(t.From, t.Dir, 17f, out goal) : Frost.Aim(t.From, t.Dir, t.Seeks ? 60f : t.Far * 1.1f, out goal)))
            {
                float k = Mathf.Min(1f, Time.deltaTime * 9f);
                t.Seeks = true;
                t.Dir = Vector3.Lerp(t.Dir, (goal - t.From).normalized, k).normalized;
                t.Far += ((goal - t.From).magnitude - t.Far) * k;
            }
            t.Age += Time.deltaTime;
            float f = t.Age / Flight;
            if (f >= 1f || t.Go == null || t.Mine && Link.Locked) return false;
            Vector3 origin = t.Mine && hand != null ? Vector3.Lerp(t.From, hand.position, f) : !t.Mine && Games.HeadOf(t.By, out var home) && (home - t.From).sqrMagnitude < 3600f ? Vector3.Lerp(t.From, home - Vector3.up * 0.4f, f) : t.From;      // back to where they are now
            Vector3 at = origin + t.Dir * Mathf.Sin(f * Mathf.PI) * t.Far;
            t.Go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, t.Age * 1500f, 0f));
            if (!t.Mine) return true;
            if (t.Dungeon) DoggoLeveling.Dungeon.Thrown(at, 1.2f, 420, DoggoLeveling.Dungeon.Stunned); else Frost.Thrown(at, t.Wide + 1f, 800);
            foreach (var kv in new List<KeyValuePair<Component, Transform>>(t.Targets))
            {
                if (kv.Key == null) { t.Targets.Remove(kv.Key); continue; }
                Vector3 nape = kv.Value != null ? kv.Value.position : kv.Key.transform.position + Vector3.up * kv.Key.transform.lossyScale.y;
                if (Vector3.Distance(nape, at) > t.Wide) continue;
                t.Targets.Remove(kv.Key);
                if (Plugin.Cut(kv.Key, "boom")) Progress.MostHits("best_throw", ++t.Hits);
            }
            return true;
        }

        private static readonly System.Reflection.FieldInfo fSolo = Safe.Field(typeof(SwordTrigger), "location"), fMulti = Safe.Field(typeof(SwordTrigger_Multi), "location"), fCrawl = Safe.Field(typeof(CrawlerSwordTrigger), "location");

        internal static Transform Nape(Component titan, bool off = false)
        {
            foreach (var s in titan.GetComponentsInChildren<SwordTrigger>(off)) if (Safe.Get(s, fSolo, -1) == 0) return s.transform;
            foreach (var s in titan.GetComponentsInChildren<SwordTrigger_Multi>(off)) if (Safe.Get(s, fMulti, -1) == 0) return s.transform;
            foreach (var s in titan.GetComponentsInChildren<CrawlerSwordTrigger>(off)) if (Safe.Get(s, fCrawl, -1) == 0) return s.transform;      // crawlers have their own
            return null;
        }

        internal static GameObject Shape(PrimitiveType type, Color c)
        {
            var g = GameObject.CreatePrimitive(type);
            var col = g.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
            var sh = Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default") ?? Shader.Find("Hidden/Internal-Colored");
            g.GetComponent<Renderer>().sharedMaterial = new Material(sh) { color = c };
            return g;
        }
    }
}
