// Thunder spears: bought once with coins. Fires a spear that explodes when it hits a titan. In a wall it just gets stuck.
// Everyone with DoggoLeveling sees the spears of others.
//
// Doggo Extras has thunder spears and a blade throw too, but never tells the others about them. When both mods are on one
// PC, this file watches what Doggo Extras fires there and passes it on. It only looks; it changes nothing in that mod.
using System;
using System.Collections.Generic;
using System.Reflection;
using AoQShared;
using BepInEx.Configuration;
using HarmonyLib;
using Photon.Pun;
using Prefabs.WarhammerTitan.Scripts;
using UnityEngine;
using Object = UnityEngine.Object;
using PunPlayer = Photon.Realtime.Player;

namespace DoggoLeveling
{
    internal static class Spears
    {
        internal const int Cost = 6000;
        private const float Speed = 90f, Drop = 5f, Radius = 8f, Wait = 2f;
        private const int BossDamage = 300;

        internal static ConfigEntry<bool> On;
        internal static Buttons Use;
        private static float next, ends;
        private static bool stuck;                       // in a wall
        private static GameObject mine;
        private static Vector3 vel;

        internal static bool Owned => Progress.Get("own_spear") == 1;

        private sealed class Spear { public GameObject Go; public Vector3 Vel; public float Until; public bool Stuck; }

        private static readonly Dictionary<int, Spear> flying = new Dictionary<int, Spear>();
        private static readonly List<int> gone = new List<int>();

        private static bool looked;
        private static FieldInfo fSpear, fVel, fBlade, fFrom, fDir, fBooms;
        private static GameObject spear, blade;

        internal static void Init()
        {
            var c = Plugin.Cfg;
            On = c.Bind("Thunder spears", "Enabled", true, "Use the thunder spears once you own them.");
            Use = new Buttons("Thunder spears", "X", "Left stick click");
        }

        internal static void Buy()
        {
            if (Owned || !Progress.Spend(Cost)) return;
            Progress.Unlock("own_spear");
            Plugin.Say("The thunder spears are yours! Fire with " + Use);
        }

        internal static void Clear() { flying.Clear(); spear = blade = mine = null; }

        internal static void Tick()
        {
            Fly();
            Fire();
            MySpear();
            if (PhotonNetwork.InRoom && Link.ExtrasHere) Watch();
        }

        // ---- mine ----

        private static void Fire()
        {
            bool pressed = Use.Pressed() && Owned && On.Value;
            if (pressed && Link.Locked) { Link.SayLocked(); pressed = false; }
            if (Link.Locked && mine != null) { Object.Destroy(mine); mine = null; }
            var pm = PlayerManager.instance;
            var hand = pm != null ? pm.rightHandAnchor : null;
            if (!pressed || hand == null || Time.time < next || StaticVariables.grabbed || StaticVariables.killed) return;
            next = Time.time + Wait;
            ends = Time.time + 4f;
            FairPlay.Shot("a thunder spear");
            if (FairPlay.Counts || !FairPlay.Whole) return;              // it only flies when its kills don't count
            stuck = false;
            if (mine != null) Object.Destroy(mine);
            vel = hand.forward * Speed;
            mine = Shape(hand.position + hand.forward * 0.5f);
            Link.SendOwn("spear", mine.transform.position, vel);
        }

        private static GameObject Shape(Vector3 at)
        {
            var g = Boomerang.Shape(PrimitiveType.Cylinder, new Color(1f, 0.9f, 0.4f, 1f));
            g.name = "DoggoLeveling_Spear";
            g.transform.localScale = new Vector3(0.05f, 0.6f, 0.05f);
            g.transform.position = at;
            return g;
        }

        private static void MySpear()
        {
            if (mine == null) return;
            if (Time.time > ends) { Object.Destroy(mine); mine = null; return; }
            if (stuck) return;
            Vector3 from = mine.transform.position;
            vel += Vector3.down * Drop * Time.deltaTime;
            bool monster = Dungeon.Touches(from, from + vel * Time.deltaTime, out Vector3 there);
            if (!Hits(from, vel * Time.deltaTime, out Vector3 at, out bool titan) && !monster)
            {
                mine.transform.SetPositionAndRotation(from + vel * Time.deltaTime, Quaternion.LookRotation(vel) * Quaternion.Euler(90f, 0f, 0f));
                return;
            }
            if (monster) { at = there; titan = true; }
            if (!titan)
            {
                stuck = true;
                ends = Time.time + 2f;
                mine.transform.position = at;
                Link.SendOwn("spearstuck", at);
                return;
            }
            Object.Destroy(mine);
            mine = null;
            Link.Boom(at, Radius);
            Link.SendOwn("spearhit", at, Radius);
            Blast(at);
        }

        /// <summary>Does it hit something on this bit of the way, and is that a titan? Not me, and not the wide zones titans see you with.</summary>
        private static bool Hits(Vector3 from, Vector3 way, out Vector3 at, out bool titan)
        {
            at = from;
            titan = false;
            var pm = PlayerManager.instance;
            var me = pm != null && pm.player != null ? pm.player.transform.root : null;
            float first = float.MaxValue;
            foreach (var h in Physics.RaycastAll(from, way.normalized, way.magnitude, ~0, QueryTriggerInteraction.Collide))
            {
                var c = h.collider;
                bool isTitan = false;
                if (h.distance >= first || Titans.Ghostly(c) || (me != null && c.transform.IsChildOf(me))) continue;
                if (c.isTrigger)                         // a titan's hit zones are triggers
                {
                    if (c is SphereCollider s && s.radius * c.transform.lossyScale.x > 6f) continue;
                    if (!IsTitan(c)) continue;
                    isTitan = true;
                }
                first = h.distance;
                titan = isTitan || IsTitan(c);
                at = h.distance > 0f ? h.point : from;   // distance 0 = it started inside
            }
            return first < float.MaxValue;
        }

        private static bool IsTitan(Collider c) =>
            c.GetComponentInParent<TitanAI_Multi>() != null || c.GetComponentInParent<TitanAI>() != null
            || c.GetComponentInParent<CrawlerAIMulti>() != null || c.GetComponentInParent<CrawlerAI>() != null
            || c.GetComponentInParent<WarhammerController>() != null || c.GetComponentInParent<NetworkArmouredTitanController>() != null
            || c.GetComponentInParent<FemaleControllerMulti>() != null || c.GetComponentInParent<NetworkEnemyController>() != null || Frost.Is(c);

        private static readonly FieldInfo fArmNape = Safe.Field(typeof(NetworkArmouredTitanController), "nape");

        private static void Blast(Vector3 at)
        {
            if (Dungeon.Fight) { Dungeon.Thrown(at, 3.5f, 800, Dungeon.Stunned); return; }
            Frost.Thrown(at, Radius, 1200);
            int kills = 0;
            foreach (var t in Plugin.Alive())
            {
                float size = t.transform.lossyScale.y;
                var nape = Boomerang.Nape(t);
                bool near = Vector3.Distance(nape != null ? nape.position : t.transform.position + Vector3.up * size, at) < Radius
                    || Vector3.Distance(t.transform.position, at) < Radius + size;
                if (near && Plugin.Cut(t, "spear")) kills++;
            }
            if (kills > 0) Progress.MostHits("best_spear", kills);
            foreach (var a in Object.FindObjectsOfType<NetworkArmouredTitanController>())
            {
                var nape = Safe.Get<GameObject>(a, fArmNape);
                if (Vector3.Distance(nape != null ? nape.transform.position : a.transform.position, at) < Radius + 3f) a.NapeHit(BossDamage);
            }
            foreach (var w in Object.FindObjectsOfType<WarhammerController>())
                if (Vector3.Distance(w.transform.position + Vector3.up * 6f, at) < Radius + 6f) w.DamageTaken(at, BossDamage, w.transform);
        }

        // ---- passing on ----

        private static void Watch()
        {
            if (!looked)
            {
                looked = true;
                var t = AccessTools.TypeByName("DoggoExtras.Moves");
                if (t != null)
                {
                    fSpear = AccessTools.Field(t, "spearGo"); fVel = AccessTools.Field(t, "spearVel");
                    fBlade = AccessTools.Field(t, "bladeGo"); fFrom = AccessTools.Field(t, "bladeFrom"); fDir = AccessTools.Field(t, "bladeDir");
                    fBooms = AccessTools.Field(t, "booms");
                }
            }
            if (fSpear != null && fVel != null)
            {
                var now = fSpear.GetValue(null) as GameObject;
                if (now != null && !ReferenceEquals(now, spear)) Link.SendOwn("spear", now.transform.position, (Vector3)fVel.GetValue(null));
                else if (now == null && !ReferenceEquals(spear, null)) Landed();
                spear = now != null ? now : null;
            }
            if (fBlade != null && fFrom != null && fDir != null)
            {
                var now = fBlade.GetValue(null) as GameObject;
                if (now != null && !ReferenceEquals(now, blade)) Link.SendThrow((Vector3)fFrom.GetValue(null), (Vector3)fDir.GetValue(null));
                blade = now != null ? now : null;
            }
        }

        /// <summary>It is gone. If it hit something there is a new explosion.</summary>
        private static void Landed()
        {
            var booms = fBooms != null ? fBooms.GetValue(null) as List<KeyValuePair<GameObject, float>> : null;
            if (booms == null || booms.Count == 0) return;
            var last = booms[booms.Count - 1];
            if (last.Key != null && Time.time - last.Value < 0.2f) Link.SendOwn("spearhit", last.Key.transform.position, last.Key.transform.localScale.x / 2f);
        }

        // ---- other players' ----

        internal static void Fired(PunPlayer from, Vector3 at, Vector3 speed)
        {
            Remove(from.ActorNumber);
            flying[from.ActorNumber] = new Spear { Go = Shape(at), Vel = Vector3.ClampMagnitude(speed, 150f), Until = Time.time + 4f };
        }

        internal static void Stuck(int actor, Vector3 at)
        {
            if (!flying.TryGetValue(actor, out var s) || s.Go == null) return;
            s.Stuck = true;
            s.Until = Time.time + 2f;
            s.Go.transform.position = at;
        }

        internal static void Remove(int actor)
        {
            if (!flying.TryGetValue(actor, out var s)) return;
            if (s.Go != null) Object.Destroy(s.Go);
            flying.Remove(actor);
        }

        // The owner's machine says where it ends.
        private static void Fly()
        {
            if (flying.Count == 0) return;
            gone.Clear();
            foreach (var kv in flying)
            {
                var s = kv.Value;
                if (s.Go == null || Time.time > s.Until) { gone.Add(kv.Key); continue; }
                if (s.Stuck) continue;
                s.Vel += Vector3.down * Drop * Time.deltaTime;
                s.Go.transform.position += s.Vel * Time.deltaTime;
                if (s.Vel.sqrMagnitude > 0.01f) s.Go.transform.rotation = Quaternion.LookRotation(s.Vel) * Quaternion.Euler(90f, 0f, 0f);
            }
            foreach (var a in gone) Remove(a);
        }
    }
}
