using System.Collections.Generic;
using UnityEngine;

namespace DoggoLeveling
{
    /// <summary>The things of a level by their kind, shared by everyone in here. FindObjectsOfType goes through all there is and makes a new array each time, and a dozen places want the titans,
    /// the players or their hands. So the lists are kept, and not more than one of them is made in a frame.</summary>
    internal static class Lists
    {
        private abstract class Kind
        {
            internal float At, Used, Old;
            internal bool Asked, Due;
            internal abstract bool Empty { get; }
            internal abstract void Look();
        }

        private sealed class Kind<T> : Kind where T : Object
        {
            internal static Kind<T> One;
            private T[] all = new T[0];
            internal override bool Empty => all.Length == 0;
            internal override void Look() { all = Object.FindObjectsOfType<T>(); At = Time.unscaledTime; Asked = Due = false; }

            /// <summary>What has gone since is taken out.</summary>
            internal T[] There()
            {
                int n = 0;
                foreach (var t in all) if (t != null) n++;
                if (n == all.Length) return all;
                var left = new T[n];
                n = 0;
                foreach (var t in all) if (t != null) left[n++] = t;
                return all = left;
            }
        }

        private static readonly List<Kind> kinds = new List<Kind>();

        /// <summary>Everything of this kind, never much older than so many seconds. New players and new titans are in it at once.</summary>
        internal static T[] Of<T>(float old) where T : Object
        {
            var k = Kind<T>.One;
            float now = Time.unscaledTime;
            if (k == null) { Kind<T>.One = k = new Kind<T>(); kinds.Add(k); k.Look(); }
            else if (now - k.Used > 3f && (k.Due || now - k.At > old)) k.Look();         // nobody wanted it for a while, so nobody kept it up to date
            k.Old = k.Asked ? Mathf.Min(k.Old, old) : old;
            k.Asked = true;
            k.Used = now;
            return k.There();
        }

        /// <summary>One of this kind, or null.</summary>
        internal static T One<T>(float old) where T : Object { var l = Of<T>(old); return l.Length > 0 ? l[0] : null; }

        /// <summary>Something was made for the whole server: the lists it may belong in are looked at again. Hooks and flares are made all the time, and are in no list.</summary>
        internal static void Made(string name)
        {
            if (name.Contains("Titan") || name.Contains("Player") || name.Contains("Multi")) foreach (var k in kinds) k.Due = true;
        }

        /// <summary>A new level: nothing of the old one is there any more.</summary>
        internal static void Clear() { foreach (var k in kinds) { k.Due = true; k.Used = -10f; } }

        internal static void Tick()
        {
            Kind next = null;
            float now = Time.unscaledTime, most = 0f;
            foreach (var k in kinds)
            {
                if (now - k.Used > 3f || !k.Due && !k.Asked) continue;
                float late = now - k.At - k.Old * (k.Empty ? 3f : 1f) + (k.Due ? 1000f : 0f);      // an empty list may get older: most kinds are not in this level at all
                if (late > most) { most = late; next = k; }
            }
            next?.Look();
        }
    }
}
