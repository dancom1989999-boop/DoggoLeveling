// The bosses walk with the game's own movement: it plans a way over the ground its titans walk on, and they follow it from corner to corner (Corner).
// On top of that the Beast Titan doesn't walk through walls: he looks along the way he wants to go, and takes the free way that is closest to it. The same as ways.c of the Quest version.
// What stops him: the edge of where the game's own titans can walk, and everything solid at the height of his knees and his chest. Titans, players and he himself don't.
using System;
using UnityEngine;
using UnityEngine.AI;

namespace DoggoLeveling
{
    internal static class Ways
    {
        private const float Look = 14f, Body = 2.2f;
        private static readonly RaycastHit[] hits = new RaycastHit[32];
        // each of those who walk this way has his own: 0 the Beast Titan, 1 the Stone Golem and the Ghost Samurai, 2 the Frost Titan, 4 the Attack Titan, 5 the Jaw Titan, 6 the Colossal Titan, 7 Rod Reiss, 8 Ymir, 9 Eren
        internal static int Who;
        private static readonly float[] held_ = new float[Slots], next_ = new float[Slots];
        private static readonly int[] side_ = { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 };
        private static readonly bool[] loose_ = new bool[Slots];

        private static Vector3 Ahead(float yaw) => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        private static bool Solid(Vector3 from, Vector3 way, float far)
        {
            int n = Physics.RaycastNonAlloc(from, way, hits, far, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = hits[i].collider;
                if (c == null || c is CharacterController || c.attachedRigidbody != null || hits[i].normal.y > 0.55f || Kit.Part(c) || c.GetComponentInParent<Photon.Pun.PhotonView>() != null) continue;
                return true;
            }
            return false;
        }
        /// <summary>The edge of the ground titans walk on. Nothing to say about it where there is none.</summary>
        private static bool Edge(Vector3 from, Vector3 to)
        {
            if (!NavMesh.SamplePosition(from, out var on, 2.5f, NavMesh.AllAreas)) return false;
            return NavMesh.Raycast(on.position, new Vector3(to.x, on.position.y, to.z), out var hit, NavMesh.AllAreas) && hit.distance < 1e5f;
        }
        private static bool Free(Vector3 p, float yaw, float far, float wide)
        {
            Vector3 way = Ahead(yaw), across = new Vector3(way.z, 0f, -way.x) * wide;
            if (Edge(p, p + way * far)) return false;
            for (int i = wide > 0f ? -1 : 0; i <= (wide > 0f ? 1 : 0); i++)
                if (Solid(p + across * i + Vector3.up * 3f, way, far) || Solid(p + across * i + Vector3.up * 9f, way, far)) return false;
            return true;
        }

        // ---- the game's own way there ----
        private const int Slots = 10;
        private static readonly NavMeshPath[] plan = new NavMeshPath[Slots];
        private static readonly Vector3[] corners = new Vector3[48], corner = new Vector3[Slots], goal = new Vector3[Slots];
        private static readonly float[] again = new float[Slots];
        private static readonly bool[] planned = new bool[Slots];

        /// <summary>Where to walk to next, on the way the game's own titans would take. Where the game knows no way, it is the place itself.</summary>
        internal static Vector3 Corner(int slot, Vector3 from, Vector3 to)
        {
            if (Time.time >= again[slot] || again[slot] > Time.time + 1f || (to - goal[slot]).sqrMagnitude > 100f || planned[slot] && Near(from, corner[slot]) < 3f)
            {
                again[slot] = Time.time + 0.5f;
                goal[slot] = to;
                planned[slot] = Plan(slot, from, to);
            }
            return planned[slot] ? new Vector3(corner[slot].x, to.y, corner[slot].z) : to;
        }
        private static float Near(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        private static bool Plan(int slot, Vector3 from, Vector3 to)
        {
            if (!NavMesh.SamplePosition(from, out var a, 12f, NavMesh.AllAreas) || !NavMesh.SamplePosition(to, out var b, 25f, NavMesh.AllAreas)) return false;
            var p = plan[slot] ?? (plan[slot] = new NavMeshPath());
            if (NavMesh.GetAreaCost(Narrow) <= 1f || !NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas & ~(1 << Narrow), p) || p.status != NavMeshPathStatus.PathComplete)
                if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, p) || p.status == NavMeshPathStatus.PathInvalid) return false;
            int n = p.GetCornersNonAlloc(corners);
            for (int i = 1; i < n - 1; i++) if (Near(corners[i], from) > 4f) { corner[slot] = corners[i]; return true; }
            if (n < 2 || p.status == NavMeshPathStatus.PathComplete) return false;                             // only the last bit is left: straight to it
            corner[slot] = corners[n - 1];
            return Near(corner[slot], from) > 4f;
        }

        private const int Narrow = 3;                        // on the ground of Doggo Maps (Floor.cs) this kind is for small titans. It costs more there, so that tells if that ground is laid

        // ---- a hole in the wall of Shiganshina is a way for titans, as long as it is there. Inside and outside have ground of their own, this hangs them together ----

        private const float Through = 32f;                   // so far from the middle of the wall the ground begins for sure, on both sides
        private static readonly NavMeshLinkInstance[] gates = new NavMeshLinkInstance[Breach.Holes];
        private static readonly bool[] linked = new bool[Breach.Holes];
        private static float nextGate, groundWas;
        internal static void Gates()
        {
            if (Time.unscaledTime < nextGate) return;
            nextGate = Time.unscaledTime + 0.5f;
            bool map = Breach.Map;
            float ground = map ? NavMesh.GetAreaCost(Narrow) : 0f;      // another ground was laid: once more
            for (int i = 0; i < Breach.Holes; i++)
            {
                bool want = map && Breach.Made(i);
                if (linked[i] && (!want || ground != groundWas)) { gates[i].Remove(); linked[i] = false; }
                if (!want || linked[i]) continue;
                Vector3 at = Breach.At(i), way = Breach.Out(i) * Through;
                if (!NavMesh.SamplePosition(at - way, out var a, 40f, NavMesh.AllAreas) || !NavMesh.SamplePosition(at + way, out var b, 40f, NavMesh.AllAreas)) continue;
                gates[i] = NavMesh.AddLink(new NavMeshLinkData { startPosition = a.position, endPosition = b.position, width = 12f, costModifier = -1f, bidirectional = true, area = 0, agentTypeID = 0 });
                linked[i] = gates[i].valid;
            }
            groundWas = ground;
        }

        internal static void Clear() { next_[Who] = 0f; loose_[Who] = false; }

        /// <summary>Titans can walk here.</summary>
        internal static bool Ground(Vector3 p) => NavMesh.SamplePosition(p, out var on, 6f, NavMesh.AllAreas) && Near(on.position, p) < 3f;

        /// <summary>Which way to turn to get there. around: it is not the straight one.</summary>
        internal static float Steer(Vector3 p, Vector3 to, out bool around)
        {
            var line = new Vector3(to.x - p.x, 0f, to.z - p.z);
            float want = Mathf.Atan2(line.x, line.z) * Mathf.Rad2Deg, far = Mathf.Clamp(line.magnitude, 5f, Look);
            if (Time.time < next_[Who]) { around = Mathf.Abs(Mathf.DeltaAngle(held_[Who], want)) > 12f; return held_[Who]; }
            next_[Who] = Time.time + 0.2f;
            loose_[Who] = false;
            for (int w = 0; w < 2; w++)
                for (int k = 0; k < 9; k++)
                    for (int s = 0; s < (k == 0 || k == 9 ? 1 : 2); s++)
                    {
                        int to1 = s == 0 ? side_[Who] : -side_[Who];
                        float a = want + to1 * k * 20f;
                        if (!Free(p, a, w == 0 ? far : 5f, w == 0 ? 3.2f : 1.2f)) continue;
                        if (k > 0) side_[Who] = to1;               // stay on this side of it
                        held_[Who] = a;
                        around = k > 0;
                        return a;
                    }
            loose_[Who] = true;                                    // he stands in something already: out of it, whatever the way
            held_[Who] = want;
            around = false;
            return want;
        }

        /// <summary>The same two for a boss who does not say who he is all the time.</summary>
        internal static float Steer(int who, Vector3 p, Vector3 to) { int was = Who; Who = who; float a = Steer(p, to, out _); Who = was; return a; }
        internal static Vector3 Step(int who, Vector3 from, Vector3 to) { int was = Who; Who = who; var p = Step(from, to); Who = was; return p; }

        /// <summary>Where this step really ends.</summary>
        internal static Vector3 Step(Vector3 from, Vector3 to)
        {
            var line = new Vector3(to.x - from.x, 0f, to.z - from.z);
            float far = line.magnitude;
            if (far < 1e-4f || loose_[Who]) return to;
            float yaw = Mathf.Atan2(line.x, line.z) * Mathf.Rad2Deg;
            if (Free(from, yaw, far + Body, 0f)) return to;
            foreach (float a in new[] { 35f, -35f, 65f, -65f })                                             // along the wall
                if (Free(from, yaw + a, far + Body, 0f)) { var p = from + Ahead(yaw + a) * far * Mathf.Cos(a * Mathf.Deg2Rad); p.y = to.y; return p; }
            return new Vector3(from.x, to.y, from.z);
        }
    }
}
