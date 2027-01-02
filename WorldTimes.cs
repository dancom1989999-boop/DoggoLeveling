// The best time anyone had for each boss. There is no server for this mod: every player keeps the whole list, and whenever two of them meet in a server they give each other
// what is better. So a record goes from player to player. A time has to be possible, and one that turns out to be false can be struck out with the list of versions on GitHub
// ("badtimes" in update.txt). The same as worldtimes.c of the Quest version.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using AoQShared;
using Photon.Pun;
using UnityEngine;
using PunPlayer = Photon.Realtime.Player;

namespace DoggoLeveling
{
    internal static class WorldTimes
    {
        internal static int Count => Records.Stats.Length * 4;
        private const int Least = 1000, Chunk = 12;               // nobody does it in less than ten seconds
        private static int[] time; private static string[] name; private static int[] bad;
        private static string file;
        private static bool dirty, seeded;
        private static float nextLook, nextSave, since;
        private static string room = "";
        private static readonly HashSet<int> told = new HashSet<int>();

        internal static int At(int boss, bool hard, bool group) => boss * 4 + (hard ? 2 : 0) + (group ? 1 : 0);
        internal static int Time_(int k) { Load(); return time[k]; }
        internal static string Name(int k) { Load(); return name[k]; }
        private static bool Possible(int k, int t) => k >= 0 && k < Count && t >= Least && t <= Records.LimitOf(k / 4) * 100 && t >= bad[k];

        private static string Tidy(string s)
        {
            var b = new StringBuilder();
            foreach (char c in Plugin.Clean(s)) if (c >= ' ' && c != ',' && c != ';' && c != '<' && c != '>' && b.Length < 24) b.Append(c);
            return b.Length == 0 ? "somebody" : b.ToString();
        }

        /// <summary>Version 2.3.0: everybody starts again. All boss times go, once: mine here, and the world's because the list has a new file and a new word between players ("wrec2").</summary>
        private static void Wipe()
        {
            if (Progress.Get("times_wiped") == 1) return;
            foreach (string boss in Records.Stats) foreach (string way in new[] { "_s", "_g", "_h_s", "_h_g" }) foreach (string what in new[] { "bt_", "bn_", "bl_" }) if (Progress.Get(what + boss + way) != 0) Progress.Put(what + boss + way, 0);
            Progress.Put("times_wiped", 1);
            try { string old = Path.Combine(Plugin.DataDir, "worldtimes.txt"); if (File.Exists(old)) File.Delete(old); } catch (Exception e) { Safe.WarnOnce("worldold", "world records: " + e.Message); }
        }
        private static void Load()
        {
            if (time != null) return;
            time = new int[Count]; name = new string[Count]; bad = new int[Count];
            for (int i = 0; i < Count; i++) name[i] = "";
            file = Path.Combine(Plugin.DataDir, "worldtimes2.txt");
            Wipe();
            try { if (File.Exists(file)) Read(File.ReadAllText(file).Replace('\n', ';'), null); } catch (Exception e) { Safe.WarnOnce("worldread", "world records: " + e.Message); }
            dirty = false;
        }
        private static void Save()
        {
            if (!dirty || Time.unscaledTime < nextSave) return;
            nextSave = Time.unscaledTime + 10f; dirty = false;
            try { File.WriteAllText(file, Pack(null).Replace(';', '\n')); } catch (Exception e) { Safe.WarnOnce("worldwrite", "world records: " + e.Message); }
        }
        private static string Pack(List<int> only)
        {
            var b = new StringBuilder();
            for (int i = 0; i < Count; i++) if (time[i] > 0 && (only == null || only.Contains(i))) b.Append(i).Append(',').Append(time[i]).Append(',').Append(name[i]).Append(';');
            return b.ToString();
        }
        /// <summary>Takes over what is better. better: which ones.</summary>
        private static void Read(string text, List<int> better)
        {
            foreach (var one in text.Split(';'))
            {
                var a = one.Split(',');
                if (a.Length != 3 || !int.TryParse(a[0], out int k) || !int.TryParse(a[1], out int t) || !Possible(k, t)) continue;
                if (time[k] > 0 && t > time[k] - 10) continue;       // less than a tenth of a second: the same fight, seen by two
                time[k] = t; name[k] = Tidy(a[2]); dirty = true; better?.Add(k);
            }
        }

        /// <summary>From the list on GitHub: "k:time k:time". Everything for this one that is faster is false.</summary>
        internal static void Strike(string line)
        {
            Load();
            foreach (var one in line.Split(' '))
            {
                var a = one.Split(':');
                if (a.Length != 2 || !int.TryParse(a[0], out int k) || !int.TryParse(a[1], out int t) || k < 0 || k >= Count) continue;
                bad[k] = t;
                if (time[k] > 0 && time[k] < t) { time[k] = 0; name[k] = ""; dirty = true; }
            }
        }

        private static string Me(bool group, int people) => Tidy(PhotonNetwork.NickName) + (group && people > 1 ? " +" + (people - 1) : "");
        /// <summary>I beat a boss and the time counts. True: nobody was faster, as far as anyone here has heard.</summary>
        internal static bool Mine(int k, int t, bool group, int people)
        {
            Load();
            if (!Possible(k, t) || time[k] > 0 && t > time[k] - 10) return false;
            time[k] = t; name[k] = Me(group, people); dirty = true;
            if (PhotonNetwork.InRoom) Link.SendOwn("wrec2", Pack(new List<int> { k }));
            return true;
        }

        internal static void Message(PunPlayer from, object[] d)
        {
            if (d.Length < 2 || !(d[1] is string s) || s.Length > 1200 || !Link.Few(from, "wrec2", 12, 1f)) return;
            Load();
            var better = new List<int>();
            Read(s, better);
            if (better.Count > 0 && Games.Host && better.Count <= Chunk) Link.SendOwn("wrec2", Pack(better));      // for the others here
        }

        private static void Give(int actor)
        {
            var l = new List<int>();
            for (int i = 0; i < Count; i++)
            {
                if (time[i] > 0) l.Add(i);
                if (l.Count == Chunk || i == Count - 1 && l.Count > 0) { Link.SendOwnTo(actor, "wrec2", Pack(l)); l.Clear(); }
            }
        }

        internal static void Tick()
        {
            if (Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + 1f;
            Load(); Save();
            string where = PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.Name : "";
            if (where != room) { room = where; since = Time.unscaledTime; told.Clear(); }
            if (where == "" || Time.unscaledTime - since < 5f) return;
            if (!seeded && !string.IsNullOrEmpty(PhotonNetwork.NickName))          // what I had before there was this list
            {
                seeded = true;
                for (int k = 0; k < Count; k++) { int t = Records.Best(k / 4, (k & 2) != 0, (k & 1) != 0); if (t > 0 && Possible(k, t) && (time[k] == 0 || t < time[k] - 10)) { time[k] = t; name[k] = Me(false, 1); dirty = true; } }
            }
            foreach (var p in PhotonNetwork.PlayerListOthers)        // the host tells everyone who comes, and everyone who comes tells the host
                if ((Games.Host || p.IsMasterClient) && Link.Has(p) && told.Add(p.ActorNumber)) { Give(p.ActorNumber); return; }
        }
    }
}
