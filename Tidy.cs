// Small things that keep a game tidy, only on your own screen:
//   - no names over the heads while a game is on, so nobody is found by his name
//   - no swords in places where nobody needs them: paintball, prop hunt, sports, basketball, dodgeball and parkour
//   - who comes in with DoggoLeveling, and with which version
// The same as tidy.c of the Quest version.
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

namespace DoggoLeveling
{
    internal static class Tidy
    {
        internal const string DeviceKey = "dgOn";                                  // "PC" or "Quest"
        private static readonly List<Behaviour> names = new List<Behaviour>();      // what is off because of us
        private static readonly List<Renderer> swords = new List<Renderer>();
        private static readonly HashSet<int> told = new HashSet<int>();
        private static readonly Queue<string> lines = new Queue<string>();
        private static float inSince, nextLine;
        private static bool inRoom, listed;

        internal static void Clear() { names.Clear(); swords.Clear(); }

        /// <summary>A game is on (a random event is not one).</summary>
        internal static bool NamesOff { get { string g = Games.On; return g != null && g != "Random event"; } }

        private static bool NoSwordsIn(string kind) => kind == "paint" || kind == "fort" || kind == "village" || kind == "gym" || kind == "hall" || kind == "parkour" || kind == "lobby";

        private static void Hide(GameObject g)
        {
            if (g == null) return;
            foreach (var r in g.GetComponentsInChildren<Renderer>(true)) if (r.enabled) { r.enabled = false; swords.Add(r); }
        }

        internal static void SlowTick()
        {
            bool noNames = NamesOff, place = Gym.Here && NoSwordsIn(Gym.Kind), mine = place && Gym.Inside;
            if (!noNames && names.Count > 0) { foreach (var c in names) if (c != null) c.enabled = true; names.Clear(); }
            // Somebody may have left the place: everything on, and off again for those who are still in it. Nothing is drawn in between.
            if (swords.Count > 0) { foreach (var r in swords) if (r != null) r.enabled = true; swords.Clear(); }
            if (mine) { var pm = PlayerManager.instance; if (pm != null) { Hide(pm.leftWeapon); Hide(pm.rightWeapon); } }
            if (PhotonNetwork.InRoom && (noNames || place))
                foreach (var na in Object.FindObjectsOfType<NetworkAssign>())
                {
                    if (na.photonView == null || na.photonView.IsMine) continue;
                    var tag = noNames ? Link.NameTag(na) : null;
                    if (tag != null) foreach (var c in tag.GetComponentsInChildren<Canvas>(true)) if (c.enabled) { c.enabled = false; names.Add(c); }
                    if (place && Link.Head(na, out var head) && Gym.Contains(head)) { Hide(na.leftWeapon); Hide(na.rightWeapon); }
                }
            Newcomers();
        }

        // ---- who has the mod ----

        private static string Prop(Photon.Realtime.Player p, string key) => p.CustomProperties != null && p.CustomProperties.TryGetValue(key, out object o) && o is string s ? Plugin.Clean(s) : "";
        private static string Which(Photon.Realtime.Player p) { string v = Prop(p, Link.Mine), on = Prop(p, DeviceKey); if (v.Length > 12) v = v.Substring(0, 12); return v + (on == "PC" || on == "Quest" ? " on " + on : ""); }

        private static void Newcomers()
        {
            float now = Time.unscaledTime;
            if (!PhotonNetwork.InRoom) { inRoom = listed = false; told.Clear(); lines.Clear(); return; }
            if (!inRoom) { inRoom = true; listed = false; inSince = now; told.Clear(); lines.Clear(); }
            told.RemoveWhere(a => PhotonNetwork.CurrentRoom.GetPlayer(a) == null);       // whoever comes back is told again
            if (now - inSince < 4f) return;                                             // everyone needs a moment to say what he has
            var here = new List<string>();
            foreach (var p in PhotonNetwork.PlayerListOthers)
            {
                if (Prop(p, Link.Mine).Length == 0 || !told.Add(p.ActorNumber)) continue;
                string name = Plugin.Clean(p.NickName), other = Prop(p, Link.Mine) != ModInfo.Version ? $". You have {ModInfo.Version}" : "";
                if (!listed) here.Add($"{name} {Which(p)}");
                else if (lines.Count < 8) lines.Enqueue($"{name} joined with DoggoLeveling {Which(p)}{other}");
            }
            if (!listed)
            {
                listed = true;
                if (here.Count > 0) lines.Enqueue("With DoggoLeveling here: " + string.Join(", ", here.GetRange(0, Mathf.Min(here.Count, 3)).ToArray()) + (here.Count > 3 ? $" and {here.Count - 3} more" : ""));
            }
            if (lines.Count > 0 && now > nextLine) { nextLine = now + 3f; Plugin.Show(lines.Dequeue()); }
        }
    }
}
