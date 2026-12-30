// The Female Titan never gets stuck on her way.
// She walks after a marker that goes along a fixed line, 15 metres at a time, but only while she is close to it. In Training and Utgard a part of that line is so far from
// where she can walk that she stops too far away: the marker waits for her, she waits for the marker. Here the marker goes on by itself when she has stopped.
// She also stood still for ever when the player she was after left the server, and when the host left. Only the host's game moves her. The same as female.c of the Quest version.
// The one that happened most: when she gives up on a player she makes HERSELF her target for three seconds. If somebody comes near at that moment, the game never takes that back:
// she is her own target for ever and stands still, mostly at the place where players start.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using AoQShared;
using PathCreation;
using Photon.Pun;
using UnityEngine;
using UnityEngine.AI;

namespace DoggoLeveling
{
    internal static class Female
    {
        private sealed class Her { internal Vector3 At; internal float Since, Seen, Self; internal int Told; }
        private static readonly Dictionary<int, Her> all = new Dictionary<int, Her>();
        private static readonly FieldInfo fPath = Safe.Field(typeof(FemaleTitanFollower), "currentPath"), fGone = Safe.Field(typeof(FemaleTitanFollower), "distanceTravelled");
        private static float next;

        internal static void Clear() => all.Clear();

        internal static void Tick()
        {
            if (Time.time < next) return;
            next = Time.time + 0.5f;
            foreach (var c in Lists.Of<FemaleControllerMulti>(1f)) if (PhotonNetwork.IsMasterClient) Watch(c, true);
            foreach (var c in Lists.Of<FemaleTitanController>(1f)) Watch(c, false);
        }

        private static T Of<T>(MonoBehaviour c, string name) { var f = Safe.Field(c.GetType(), name); return f != null && f.GetValue(c) is T v ? v : default(T); }
        private static void Put(MonoBehaviour c, string name, object v) => Safe.Field(c.GetType(), name)?.SetValue(c, v);
        private static object Call(MonoBehaviour c, string name, params object[] a) => Safe.Method(c.GetType(), name)?.Invoke(c, a);

        private static void Lose(MonoBehaviour c, bool server, NavMeshAgent agent, Transform marker)
        {
            if (server && Of<bool>(c, "upClose")) c.GetComponent<PhotonView>()?.RPC("SetBool_RPC", RpcTarget.AllViaServer, "upClose", false);
            Put(c, "upClose", false); Put(c, "attacking", false); Put(c, "target", marker);
            if (agent != null) agent.speed = 7f;
        }

        private static void Watch(MonoBehaviour c, bool server)
        {
            int id = c.GetInstanceID();
            float t = Time.time;
            if (!all.TryGetValue(id, out var her)) { all[id] = her = new Her { At = c.transform.position, Since = t, Seen = t }; return; }
            if (t - her.Seen < 6f || Of<bool>(c, "dead")) { her.Since = t; return; }                       // she is still arriving
            var agent = Of<NavMeshAgent>(c, "agent");
            var marker = Of<Transform>(c, "follower");
            if (marker == null) return;
            if (server && agent == null)                                                                   // the host left, and now it is me: nobody has told her what to do
            {
                agent = c.GetComponent<NavMeshAgent>();
                if (agent == null) return;
                Put(c, "agent", agent); Put(c, "target", marker);
                Of<GameObject>(c, "followerObject")?.SetActive(true);
                Call(c, "InitialSpawn");
                c.Invoke("DismissFemale", 240f);
                her.Seen = t;
                Safe.Log?.LogInfo("Female Titan: the host left, she goes on with me");
                return;
            }
            // Her legs were cut: she falls, lies there and gets up, for up to 6.5 seconds. The game makes her her own target for that long and says so with this. Hands off:
            // sent on her way before she stands, she slid over the ground on her knees
            if (Of<bool>(c, "fleeTransition")) { her.Self = 0f; her.At = c.transform.position; her.Since = t; return; }
            var target = Of<Transform>(c, "target");
            if (target == null)                                                                            // the player she was after has left, and with him the loop that moves her has ended
            {
                Put(c, "target", marker); Put(c, "upClose", false);
                if (server)
                {
                    c.GetComponent<PhotonView>()?.RPC("SetBool_RPC", RpcTarget.AllViaServer, "upClose", false);
                    Put(c, "attacking", true);
                    Call(c, "TriggerZone_RPC", 6, "", "");                                                 // the game's own way to lose him
                }
                Put(c, "attacking", false);
                if (agent != null) agent.speed = 7f;
                if (Call(c, "SetDestinationCR") is IEnumerator loop) c.StartCoroutine(loop);
                her.Since = t;
                Safe.Log?.LogInfo("Female Titan: the player she was after is gone, she goes back to her way");
                return;
            }
            var at = c.transform.position;
            if (target == c.transform)                                                                     // she waits for herself. The game does that for three seconds, longer is the mistake
            {
                if (her.Self <= 0f) her.Self = t;
                if (t - her.Self < 4f) return;
                Lose(c, server, agent, marker);
                her.Self = 0f; her.At = at; her.Since = t;
                Safe.Log?.LogInfo($"Female Titan: at {at.x:0} {at.z:0} she was waiting for herself, she goes back to her way");
                return;
            }
            her.Self = 0f;
            if (Vector3.Distance(at, her.At) > 3f) { her.At = at; her.Since = t; return; }
            if (target != marker)
            {
                var way = target.position - at; way.y = 0f;                                                // she wants a player she can't get to, or who is long gone
                if (way.magnitude < 25f || t - her.Since < 8f) return;
                Lose(c, server, agent, marker);
                her.Since = t;
                Safe.Log?.LogInfo($"Female Titan: at {at.x:0} {at.z:0} she can't get to the player she is after, she goes back to her way");
                return;
            }
            if (t - her.Since < 2f) return;
            var f = marker.GetComponent<FemaleTitanFollower>();
            var path = f != null && fPath != null ? fPath.GetValue(f) as PathCreator : null;
            if (path == null || fGone == null) return;
            float gone = (float)fGone.GetValue(f) + 15f;
            if (her.Told++ < 20) Safe.Log?.LogInfo($"Female Titan: stopped at {at.x:0} {at.z:0}, her marker at {marker.position.x:0} {marker.position.z:0} is out of reach. It goes on");
            fGone.SetValue(f, gone);
            marker.position = path.path.GetPointAtDistance(gone, EndOfPathInstruction.Loop);
            her.Since = t - 1f;                                                                            // still out of reach? then the next step comes soon
        }
    }
}
