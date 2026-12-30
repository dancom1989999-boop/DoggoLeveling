// Races through checkpoints. Everyone can build a course and start a race; everyone with DoggoLeveling sees the checkpoints.
// Your course is saved per map. Each player's own machine keeps their time and tells the others.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BepInEx.Configuration;
using Photon.Pun;
using UnityEngine;
using PunPlayer = Photon.Realtime.Player;

namespace DoggoLeveling
{
    internal static class Races
    {
        private const int MaxPoints = 30;
        internal static ConfigEntry<float> Size;

        private static readonly List<Vector3> mine = new List<Vector3>();
        private static readonly Dictionary<int, List<Vector3>> theirs = new Dictionary<int, List<Vector3>>();
        private static float best;                       // of my own course, 0 = none
        private static bool shown, redraw;               // my course is out for everyone to see
        private static int players;
        private static float resend1, resend2;

        private static List<Vector3> track;              // the race I am in, or null
        private static bool myCourse, alone;
        private static int id, starter, at, count, made;
        private static float radius, go;
        private static readonly Dictionary<int, int> reached = new Dictionary<int, int>();
        private static readonly List<string> results = new List<string>();

        private static readonly List<GameObject> drawn = new List<GameObject>();

        internal static void Init() =>
            Size = Plugin.Cfg.Bind("Races", "CheckpointSize", 6f, new ConfigDescription("How close you must get to a checkpoint, in metres.", new AcceptableValueRange<float>(2f, 25f)));

        private static string CourseFile => Path.Combine(Plugin.DataDir, "race_" + Plugin.Map + ".txt");

        // ---- building ----

        internal static void OnScene()
        {
            track = null;
            shown = redraw = false;
            drawn.Clear();                               // destroyed with the level
            theirs.Clear();
            results.Clear();
            reached.Clear();
            mine.Clear();
            players = 0;
            resend1 = resend2 = 0f;
            best = 0f;
            if (!File.Exists(CourseFile)) return;
            foreach (var line in File.ReadAllLines(CourseFile))
            {
                var p = line.Split(' ');
                if (p.Length == 2 && p[0] == "best") Number(p[1], out best);
                else if (p.Length == 3 && mine.Count < MaxPoints && Number(p[0], out float x) && Number(p[1], out float y) && Number(p[2], out float z)) mine.Add(new Vector3(x, y, z));
            }
        }

        private static bool Number(string s, out float v) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);

        private static void SaveCourse()
        {
            var l = new List<string> { string.Format(CultureInfo.InvariantCulture, "best {0:0.00}", best) };
            foreach (var v in mine) l.Add(string.Format(CultureInfo.InvariantCulture, "{0:0.00} {1:0.00} {2:0.00}", v.x, v.y, v.z));
            File.WriteAllLines(CourseFile, l.ToArray());
        }

        private static bool Me(out Vector3 pos)
        {
            var pm = PlayerManager.instance;
            bool ok = pm != null && pm.player != null;
            pos = ok ? pm.player.transform.position : Vector3.zero;
            return ok;
        }

        internal static void AddPoint()
        {
            if (!Me(out var p)) { Plugin.Say("Go into a level first", true); return; }
            if (mine.Count >= MaxPoints) { Plugin.Say($"{MaxPoints} checkpoints is the most", true); return; }
            mine.Add(p);
            Changed();
            Plugin.Say($"Checkpoint {mine.Count} added");
        }

        internal static void RemovePoint()
        {
            if (mine.Count == 0) return;
            mine.RemoveAt(mine.Count - 1);
            Changed();
        }

        /// <summary>A course of rings through the air of this map, to fly through with your hooks. Another one each time.</summary>
        internal static void Rings()
        {
            if (!Me(out var from) || Gym.Inside) { Plugin.Say("Go to the normal map first", true); return; }
            mine.Clear();
            float way = UnityEngine.Random.Range(0f, 360f);
            Vector3 at = from;
            for (int tries = 0; tries < 120 && mine.Count < 14; tries++)
            {
                float turn = way + UnityEngine.Random.Range(-55f, 55f);
                Vector3 q = at + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * UnityEngine.Random.Range(28f, 48f), off = q - from;
                off.y = 0f;
                if (off.magnitude > 170f) { way = Mathf.Atan2(from.x - at.x, from.z - at.z) * Mathf.Rad2Deg; continue; }        // back towards the middle
                // The highest thing there: a roof, a tree or the ground.
                if (!Physics.Raycast(new Vector3(q.x, from.y + 120f, q.z), Vector3.down, out var hit, 300f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(hit.point.y - from.y) > 45f) { way += 40f; continue; }
                q.y = hit.point.y + UnityEngine.Random.Range(7f, 15f);
                mine.Add(q);
                way = turn;
                at = q;
            }
            if (mine.Count < 4) mine.Clear();
            Changed();
            if (mine.Count == 0) Plugin.Say("There is no room for a course here", true); else Plugin.Say($"{mine.Count} rings are up. Start the race, alone or with everyone");
        }

        internal static void DeleteCourse() { mine.Clear(); Changed(); }

        private static void Changed()
        {
            best = 0f;                                   // the old time was for another course
            SaveCourse();
            Shown = true;
        }

        /// <summary>My checkpoints are out: for me and for everyone here who has the mod.</summary>
        internal static bool Shown
        {
            get => shown;
            set { shown = value; redraw = true; Share(); }
        }

        internal static bool HasCourse => mine.Count >= 2;
        internal static bool Racing => track != null;
        internal static bool CanEnd => track != null && !alone && (starter == Actor || Games.Host);
        private static int Actor => PhotonNetwork.InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : 0;

        private static void Share()
        {
            if (PhotonNetwork.InRoom) Link.SendOwn("course", shown ? Pack(mine) : new float[0]);
        }

        private static float[] Pack(List<Vector3> l)
        {
            var f = new float[l.Count * 3];
            for (int i = 0; i < l.Count; i++) { f[i * 3] = l[i].x; f[i * 3 + 1] = l[i].y; f[i * 3 + 2] = l[i].z; }
            return f;
        }

        /// <summary>From another player: null if it makes no sense.</summary>
        private static List<Vector3> Unpack(float[] f)
        {
            if (f == null || f.Length % 3 != 0 || f.Length > MaxPoints * 3) return null;
            foreach (var x in f) if (!(Mathf.Abs(x) < 20000f)) return null;
            var l = new List<Vector3>();
            for (int i = 0; i < f.Length; i += 3) l.Add(new Vector3(f[i], f[i + 1], f[i + 2]));
            return l;
        }

        // ---- starting and stopping ----

        internal static void StartRace(bool everyone)
        {
            if (!Me(out _)) { Plugin.Say("Go into a level first", true); return; }
            if (!HasCourse) { Plugin.Say("Add at least 2 checkpoints first", true); return; }
            if (everyone && !PhotonNetwork.InRoom) { Plugin.Say("You are not in a server", true); return; }
            if (track != null) { Plugin.Say("Leave the race you are in first", true); return; }
            int number = Actor * 1000 + ++made % 1000;
            if (everyone) Link.SendOwn("race", number, Pack(mine), Size.Value);
            Begin(new List<Vector3>(mine), Size.Value, number, Actor, everyone ? 10f : 3f);
            myCourse = true;
            alone = !everyone;
            Plugin.Show(everyone ? "Race in 10 seconds! Go near the green checkpoint" : "Go near the green checkpoint");
        }

        private static void Begin(List<Vector3> points, float size, int number, int by, float wait)
        {
            track = points;
            radius = size;
            id = number;
            starter = by;
            at = 0;
            count = 4;
            go = Time.time + wait;
            myCourse = alone = false;
            reached.Clear();
            results.Clear();
            Draw();
        }

        internal static void Leave()
        {
            if (track == null) return;
            track = null;
            Draw();
        }

        /// <summary>The host of the server has left: a race for everyone is over too.</summary>
        internal static void HostLeft() { if (track == null || alone) return; Leave(); Plugin.Show("The host has left. The race is over"); }

        internal static void EndForAll()
        {
            if (!CanEnd) return;
            Link.SendOwn("racestop", id);
            Leave();
            Plugin.Say("Race ended for everyone");
        }

        // ---- from other players ----

        internal static void Message(PunPlayer from, string what, object[] d)
        {
            string name = Plugin.Clean(from.NickName);
            switch (what)
            {
                case "course":
                    var course = d.Length > 1 ? Unpack(d[1] as float[]) : null;
                    if (course == null) return;
                    if (course.Count == 0) theirs.Remove(from.ActorNumber); else theirs[from.ActorNumber] = course;
                    redraw = true;
                    break;
                case "race":
                    var points = d.Length > 3 && d[1] is int ? Unpack(d[2] as float[]) : null;
                    if (points == null || points.Count < 2 || !(d[3] is float size) || track != null || !Me(out _) || !Link.Ready(from, "race", 10f)) return;
                    Begin(points, Mathf.Clamp(size, 2f, 25f), (int)d[1], from.ActorNumber, 10f);
                    Plugin.Show($"{name} started a race! 10 seconds. Go near the green checkpoint");
                    break;
                case "racecp":
                    if (d.Length > 2 && d[1] is int a && a == id && d[2] is int cp) reached[from.ActorNumber] = cp;
                    break;
                case "racedone":
                    if (d.Length < 3 || !(d[1] is int b) || b != id || !(d[2] is float time) || !Link.Ready(from, "racedone", 5f)) return;
                    reached[from.ActorNumber] = int.MaxValue;
                    results.Add($"{name} {time:0.00} s");
                    Plugin.Show($"{name} finished {Place(results.Count)}: {time:0.00} s");
                    break;
                case "racestop":
                    if (track == null || alone || d.Length < 2 || !(d[1] is int c) || c != id || (from.ActorNumber != starter && !from.IsMasterClient)) return;
                    Leave();
                    Plugin.Show($"{name} ended the race");
                    break;
            }
        }

        private static string Place(int n) => n + (n % 100 >= 11 && n % 100 <= 13 ? "th" : n % 10 == 1 ? "st" : n % 10 == 2 ? "nd" : n % 10 == 3 ? "rd" : "th");

        // ---- racing ----

        internal static void Tick()
        {
            if (track == null) return;
            float t = Time.time - go;
            if (t < 0f)
            {
                int n = Mathf.CeilToInt(-t);
                if (n < count) { count = n; Plugin.Show(n.ToString()); }
                return;
            }
            if (count > 0) { count = 0; Plugin.Show("Go!"); }
            if (t > 600f) { Leave(); Plugin.Show("The race took too long"); return; }
            if (!Me(out var p) || Vector3.Distance(p, track[at]) > radius) return;
            at++;
            int before = 0;
            foreach (var kv in reached) if (kv.Value >= at) before++;
            string place = alone ? "" : "  " + Place(before + 1);
            if (at < track.Count)
            {
                if (!alone) Link.SendOwn("racecp", id, at);
                Plugin.Show($"{at}/{track.Count}  {t:0.00} s{place}");
                Draw();
                return;
            }
            if (!alone) { Link.SendOwn("racedone", id, t); results.Add($"You {t:0.00} s"); place = " " + Place(results.Count); }
            bool record = myCourse && (best <= 0f || t < best);
            if (record) { best = t; SaveCourse(); }
            Plugin.Show($"Finished{place}: {t:0.00} s" + (record ? ". New best!" : ""));
            if (!alone && (reached.Count > 0 || results.Count > 1)) Progress.Raced(t, results.Count == 1);
            Leave();
        }

        internal static string Status()
        {
            if (track == null) return results.Count > 0 ? "Last race: " + string.Join(", ", results.ToArray()) : "No race running";
            return Time.time < go ? $"Starts in {Mathf.CeilToInt(go - Time.time)}" : $"Checkpoint {at} of {track.Count}, {Time.time - go:0} s";
        }

        internal static string Course() => (mine.Count == 1 ? "1 checkpoint" : mine.Count + " checkpoints") + (best > 0f ? $", best {best:0.00} s" : "");

        internal static void SlowTick()
        {
            int now = PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.PlayerCount : 0;
            if (now != players)
            {
                // Someone new hasn't seen my checkpoints. Twice, as they may still be loading the level.
                if (now > players && shown) { resend1 = Time.time + 4f; resend2 = Time.time + 15f; }
                players = now;
                foreach (var a in new List<int>(theirs.Keys))
                    if (now == 0 || PhotonNetwork.CurrentRoom.GetPlayer(a) == null) { theirs.Remove(a); redraw = true; }
            }
            if (resend1 > 0f && Time.time > resend1) { resend1 = 0f; if (shown) Share(); }
            if (resend2 > 0f && Time.time > resend2) { resend2 = 0f; if (shown) Share(); }
            if (redraw && track == null) Draw();
        }

        // ---- what you see ----

        private static void Draw()
        {
            redraw = false;
            foreach (var g in drawn) if (g != null) UnityEngine.Object.Destroy(g);
            drawn.Clear();
            if (track != null)                           // in a race only its own checkpoints
            {
                for (int i = at; i < track.Count; i++) Ball(track[i], radius, i == at ? new Color(0.2f, 1f, 0.3f, 0.35f) : new Color(0.3f, 0.6f, 1f, 0.12f));
                if (at >= track.Count) return;
                var pole = Boomerang.Shape(PrimitiveType.Cylinder, new Color(0.2f, 1f, 0.3f, 0.3f));      // so you can find the next one
                pole.name = "DoggoLeveling_NextCheckpoint";
                pole.transform.localScale = new Vector3(0.5f, 40f, 0.5f);
                pole.transform.position = track[at] + Vector3.up * 40f;
                drawn.Add(pole);
                return;
            }
            if (shown) foreach (var p in mine) Ball(p, Size.Value, new Color(0.3f, 0.6f, 1f, 0.2f));
            if (Link.Is(Link.Race)) foreach (var l in theirs.Values) foreach (var p in l) Ball(p, 6f, new Color(1f, 0.6f, 0.15f, 0.2f));
        }

        internal static void Redraw() => redraw = true;

        private static void Ball(Vector3 at, float r, Color c)
        {
            var g = Boomerang.Shape(PrimitiveType.Sphere, c);
            g.name = "DoggoLeveling_Checkpoint";
            g.transform.position = at;
            g.transform.localScale = Vector3.one * r * 2f;
            drawn.Add(g);
        }
    }
}
