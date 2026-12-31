// Small things that all parts of the mod use: the small models of art/beasts.txt, the bits that fly about (dust, leaves, sparks, splinters), a push for the player, and the shaking of the hands.
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DoggoLeveling
{
    internal static class Bits
    {
        private static Dictionary<string, Pet> models;
        private static float buzzEnds;

        internal static void Init()
        {
            models = new Dictionary<string, Pet>();
            foreach (var p in Pets.Read(Pics.Lines("beasts.txt"))) models[p.Id] = p;
        }
        internal static void Tick()
        {
            if (models != null) BitsTick(Mathf.Min(Time.deltaTime, 0.1f));
        }

        internal static Pet Model(string id) => models != null && id != null && models.TryGetValue(id, out var p) ? p : null;

        /// <summary>One object with the whole shape of a model in it.</summary>
        internal static GameObject Thing(string id)
        {
            var p = Model(id);
            return p != null ? Frost.Thing(p) : null;
        }

        // ---- dust, leaves and sparks ----

        private sealed class Bit { internal GameObject Go; internal Vector3 At, Way; internal float Born, Ends, Size, Grow; internal bool Falls; }
        private static readonly List<Bit> bits = new List<Bit>();

        internal static void AddBit(string model, Vector3 where, Vector3 way, float time, float size, float grow, bool falls)
        {
            if (Air.Instead(model, where, way, time, size, grow)) return;
            if (bits.Count >= Detail.MostBits) return;
            var g = Thing(model);
            if (g == null) return;
            g.transform.SetPositionAndRotation(where, model == "healring" || model == "spellmark" ? Quaternion.identity : UnityEngine.Random.rotation);
            g.transform.localScale = Vector3.one * size;
            bits.Add(new Bit { Go = g, At = where, Way = way, Born = Time.time, Ends = Time.time + time, Size = size, Grow = grow, Falls = falls });
        }

        private static void BitsTick(float dt)
        {
            for (int i = bits.Count - 1; i >= 0; i--)
            {
                var b = bits[i];
                if (b.Go == null || Time.time > b.Ends) { if (b.Go != null) Object.Destroy(b.Go); bits.RemoveAt(i); continue; }
                if (b.Falls) b.Way.y -= 14f * dt;
                b.At += b.Way * dt;
                float life = (Time.time - b.Born) / Mathf.Max(0.01f, b.Ends - b.Born);
                b.Go.transform.position = b.At;
                b.Go.transform.localScale = Vector3.one * (b.Falls ? b.Size * (1f - life * 0.6f) : b.Size + b.Grow * life);
            }
        }

        internal static void Push(Vector3 by)
        {
            var pm = PlayerManager.instance;
            if (pm == null || pm.player == null) return;
            var body = pm.player.GetComponent<CharacterController>();
            if (body == null) body = pm.player.GetComponentInParent<CharacterController>();
            if (body != null && body.enabled) body.Move(by);
        }

        /// <summary>The hands stop shaking, also when I am not in the dungeon.</summary>
        internal static void StopBuzz()
        {
            if (buzzEnds <= 0f || Time.time < buzzEnds) return;
            buzzEnds = 0f;
            OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.RTouch);
            OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.LTouch);
        }

        internal static void NoBuzz() { if (buzzEnds > 0f) { buzzEnds = 0.001f; StopBuzz(); } }
        internal static void Buzz(bool left, float strong, float time)
        {
            OVRInput.SetControllerVibration(0.6f, strong, left ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch);
            buzzEnds = Time.time + time;
        }
    }
}
