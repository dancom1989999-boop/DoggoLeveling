// The way from Online.cs to the database: who I am there, one question after the other, and when to ask again.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using AoQShared;
using Photon.Pun;
using UnityEngine;
using UnityEngine.Networking;

namespace DoggoLeveling
{
    internal static partial class Online
    {
        // Both are no secrets: they only say which database it is. What anyone may do in it is in its rules.
        private const string Base = "https://doggoleveling-default-rtdb.firebaseio.com/", Key = "AIzaSyA3rtvBTHy7jZpv1kySqFgvUkdQx8qIe3I";
        private const string LogIn = "https://identitytoolkit.googleapis.com/v1/accounts:", Again = "https://securetoken.googleapis.com/v1/token?key=";
        internal const string CodeKey = "dgCode";                // my friend code, for the others in my server

        private struct Job { internal string What, Where, Body; internal Action<int, object> Then; }
        private static readonly Queue<Job> jobs = new Queue<Job>();
        private static MonoBehaviour owner;
        private static bool working, beating, wasIn;
        private static string refresh = "", token = "";
        private static float tokenEnds, nextBeat, lastFull = -1000f, clansAt = -1000f;
        private static double ahead;                             // the clock of the server, compared with mine

        internal static bool On { get; private set; }
        internal static bool Place { get; private set; } = true; // my friends see where I am
        internal static bool Busy => working || beating;
        internal static string Problem = "", Letters = "";       // Letters: what I wore before there were real clans, to begin a new one with

        private static string SaveFile => Path.Combine(Plugin.DataDir, "friends.txt");

        internal static void Init(MonoBehaviour me)
        {
            owner = me;
            Send = (what, where, body, then) => { jobs.Enqueue(new Job { What = what, Where = where, Body = body, Then = then }); if (!working) owner.StartCoroutine(Work()); };
            Me = Myself_;
            Now = () => (DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds + ahead;
            Tell = (s, bad) => { if (bad || Menus.Open) Plugin.Say(s, bad); else Plugin.Show(s, true); Keep(); };
            Joined = Extra.InClan;
            Dice = n => UnityEngine.Random.Range(0, n);
            Load();
        }

        private static Self Myself_()
        {
            string room = null, map = "";
            if (Place && PhotonNetwork.InRoom && !PhotonNetwork.OfflineMode && PhotonNetwork.CurrentRoom != null) { room = PhotonNetwork.CurrentRoom.IsVisible ? PhotonNetwork.CurrentRoom.Name : "private"; map = Plugin.Map.Replace('_', ' '); }
            return new Self { Name = Plugin.Clean(PhotonNetwork.NickName), Room = room, Map = map, Level = Progress.Level, Kills = Progress.Get("kills"), Awards = Progress.AwardsGot, Week = Extra.ThisWeek, WeekKills = Extra.MyWeek };
        }

        // ---- what stays on this PC ----

        private static void Load()
        {
            try
            {
                if (!File.Exists(SaveFile)) return;
                foreach (string line in File.ReadAllLines(SaveFile))
                {
                    int i = line.IndexOf('=');
                    if (i < 0) continue;
                    string v = line.Substring(i + 1);
                    switch (line.Substring(0, i))
                    {
                        case "on": On = v == "1"; break;
                        case "place": Place = v != "0"; break;
                        case "id": Uid = v; break;
                        case "code": Code = Real(v) ? v : ""; break;
                        case "login": refresh = v; break;
                        case "asked": Asked = Fits(v) ? v : ""; break;
                        case "sent": foreach (string s in v.Split(',')) if (s.Length > 0) Sent.Add(s); break;
                    }
                }
            }
            catch (Exception e) { Safe.WarnOnce("friends-load", "friends: " + e.Message); }
        }
        private static void Keep()
        {
            try { File.WriteAllText(SaveFile, "This file is your key to your friends and your clan. Give it to nobody.\non=" + (On ? 1 : 0) + "\nplace=" + (Place ? 1 : 0) + "\nid=" + Uid + "\ncode=" + Code + "\nlogin=" + refresh + "\nasked=" + Asked + "\nsent=" + string.Join(",", new List<string>(Sent).ToArray()) + "\n"); }
            catch (Exception e) { Safe.WarnOnce("friends-save", "friends: " + e.Message); }
        }

        // ---- on and off ----

        internal static void Switch(bool yes)
        {
            if (On == yes) return;
            if (yes) { Letters = Extra.Clan; On = true; Problem = ""; nextBeat = 0f; lastFull = -1000f; }
            else
            {
                if (Uid.Length > 0) Send("PUT", "where/" + Uid, "null", (_, __) => { });       // nobody sees where I am from now on
                On = false; Known = false;
                if (PhotonNetwork.InRoom) Link.Publish(CodeKey, "");
            }
            Keep();
        }
        internal static void SwitchPlace() { Place = !Place; nextBeat = 0f; Keep(); }
        internal static void DeleteAll()
        {
            if (beating) { Plugin.Say("Busy for a moment. Press it again", true); return; }
            beating = true;                                      // or it would tell about me again in between
            Delete(ok =>
            {
                beating = false;
                if (!ok) { Lost(); return; }
                string t = token;
                On = false;
                if (PhotonNetwork.InRoom) Link.Publish(CodeKey, "");
                owner.StartCoroutine(Ask("POST", LogIn + "delete?key=" + Key, "{\"idToken\":" + Q(t) + "}", "application/json", (_, __) => { }));
                Forget();
                refresh = token = "";
                Keep();
                Plugin.Say("Everything about you is out of the database");
            });
        }

        // ---- every frame ----

        internal static void Tick()
        {
            if (!On || owner == null) return;
            float t = Time.unscaledTime;
            bool watching = QuestMenu.AtFriends;
            bool inside = PhotonNetwork.InRoom;
            if (inside != wasIn) { wasIn = inside; nextBeat = Mathf.Min(nextBeat, t + 4f); }      // my friends should not look for me where I was
            if ((watching || Pals.Looking) && nextBeat > t + 20f) nextBeat = t + 1f;          // you look at it: it has to be fresh
            if (t < nextBeat || Busy) return;
            bool full = watching || Pals.Looking || t > lastFull + 300f;
            if (full) lastFull = t;
            beating = true;
            nextBeat = t + 90f;
            Beat(full, () =>
            {
                beating = false;
                nextBeat = Time.unscaledTime + (Trouble ? 60f : QuestMenu.AtFriends ? 20f : Pals.Looking ? 25f : 85f);
                if (!Trouble) Problem = "";
                Keep();
            });
            if (PhotonNetwork.InRoom && Code.Length > 0) Link.Publish(CodeKey, Code);
        }
        internal static void FreshClans(bool now = false) { if (!On || !now && Time.unscaledTime < clansAt + 60f) return; clansAt = Time.unscaledTime; LoadClans(null); }

        // ---- the questions ----

        private static IEnumerator Work()
        {
            working = true;
            while (jobs.Count > 0)
            {
                var j = jobs.Dequeue();
                if (token.Length == 0 || Time.unscaledTime > tokenEnds) yield return Enter();
                int code = 0;
                string text = null;
                if (token.Length > 0) yield return Ask(j.What, Base + Where(j.Where) + ".json?auth=" + token, j.Body, "application/json", (c, s) => { code = c; text = s; });
                try { j.Then(code, code == 200 ? Parse(text) : null); }
                catch (Exception e) { Safe.WarnOnce("friends-then", "friends: " + e); beating = false; }
            }
            working = false;
        }
        private static string Where(string path) { var a = path.Split('/'); for (int i = 0; i < a.Length; i++) a[i] = UnityWebRequest.EscapeURL(a[i]); return string.Join("/", a); }

        /// <summary>A pass for an hour. The first time the database gives me a number of my own, without a name or an address.</summary>
        private static IEnumerator Enter()
        {
            token = "";
            int code = 0;
            string text = null;
            bool first = refresh.Length == 0;
            if (first) yield return Ask("POST", LogIn + "signUp?key=" + Key, "{\"returnSecureToken\":true}", "application/json", (c, s) => { code = c; text = s; });
            else yield return Ask("POST", Again + Key, "grant_type=refresh_token&refresh_token=" + UnityWebRequest.EscapeURL(refresh), "application/x-www-form-urlencoded", (c, s) => { code = c; text = s; });
            var d = Map(Parse(text));
            if (code != 200)
            {
                Problem = text != null && text.Contains("USER_DISABLED") ? "The maker of the mod has shut you out of the friends and clans" : "No connection to the friends and clans";
                if (text != null && text.Contains("USER_NOT_FOUND")) { Forget(); refresh = ""; }        // it is gone there: start again the next time
                yield break;
            }
            Uid = Str(d, first ? "localId" : "user_id");
            refresh = Str(d, first ? "refreshToken" : "refresh_token");
            token = Str(d, first ? "idToken" : "id_token");
            tokenEnds = Time.unscaledTime + 3000f;               // it lasts 3600 seconds
            Keep();
        }

        private static IEnumerator Ask(string what, string url, string body, string kind, Action<int, string> then)
        {
            using (var r = new UnityWebRequest(url, what, new DownloadHandlerBuffer(), body != null ? new UploadHandlerRaw(Encoding.UTF8.GetBytes(body)) : null))
            {
                if (body != null) r.SetRequestHeader("Content-Type", kind);
                r.timeout = 15;
                yield return r.SendWebRequest();
                if (DateTime.TryParse(r.GetResponseHeader("Date"), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var there)) ahead = (there - DateTime.UtcNow).TotalMilliseconds;
                then(r.isNetworkError ? 0 : (int)r.responseCode, r.downloadHandler.text);
            }
        }
    }
}
