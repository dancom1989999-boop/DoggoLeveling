// Friends and clans over the internet: a small database of our own (Firebase). Nothing is sent before the player has switched it on (the page Friends).
// What goes there: the name in the game, level, kills, awards, when he was last here, his clan, and for his friends only: the server and the map.
// The rules in the database say who can read and write what, so a changed mod can't do more than this one. This file only thinks; OnlineNet.cs does the sending.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DoggoLeveling
{
    internal static partial class Online
    {
        internal struct Self { internal string Name, Room, Map; internal int Level, Kills, Awards, Week, WeekKills; }
        internal sealed class Person
        {
            internal string Uid, Name, Room, Map;
            internal int Level, Kills, Awards, Week, WeekKills;
            internal double Seen;
            internal bool On => Seen > 0 && Now() - Seen < OnFor;
        }
        internal sealed class Band { internal string Tag, Owner; internal List<Person> In = new List<Person>(); internal Person Chief => In.Find(p => p.Uid == Owner); }

        private const double OnFor = 200000;                     // milliseconds: a bit more than two times that it tells it is here
        internal static Action<string, string, string, Action<int, object>> Send;       // what, where, with what, and then: the answer (200 = good) with what came back
        internal static Func<Self> Me;
        internal static Func<double> Now;
        internal static Action<string, bool> Tell;
        internal static Action<string> Joined;                   // the clan I am in, "" = none: when it is known, and when it changes
        internal static Func<int, int> Dice;

        internal static string Uid = "", Code = "", Asked = "";  // Asked: the clan that I want to be let in
        internal static string Clan = "";
        internal static bool Known, Trouble;                     // Known: the database has told how things are. Trouble: the last try failed
        internal static Band Mine;
        internal static readonly List<Person> Friends = new List<Person>(), Wants = new List<Person>(), Joins = new List<Person>(), Everyone = new List<Person>();
        internal static readonly List<Band> Clans = new List<Band>();
        internal static bool Chief => Mine != null && Mine.Owner == Uid;
        internal static bool EveryoneRefused;
        private static readonly HashSet<string> told = new HashSet<string>();
        internal static readonly HashSet<string> Sent = new HashSet<string>();      // whom I asked, so that it can be taken back

        internal static void Forget()
        {
            Uid = Code = Asked = Clan = ""; Known = Trouble = false; Mine = null;
            Friends.Clear(); Wants.Clear(); Joins.Clear(); Everyone.Clear(); Clans.Clear(); told.Clear(); Sent.Clear();
        }

        // ---- writing ----

        private const string Stamp = "{\".sv\":\"timestamp\"}", Nothing = "null";
        internal static string Q(string s)
        {
            var b = new StringBuilder("\"");
            foreach (char c in s ?? "") if (c == '"' || c == '\\') b.Append('\\').Append(c); else if (c < ' ') b.Append(' '); else b.Append(c);
            return b.Append('"').ToString();
        }
        private static string Patch(params string[] pairs)
        {
            var b = new StringBuilder("{");
            for (int i = 0; i + 1 < pairs.Length; i += 2) { if (i > 0) b.Append(','); b.Append(Q(pairs[i])).Append(':').Append(pairs[i + 1]); }
            return b.Append('}').ToString();
        }
        private static int In(int v, int most) => v < 0 ? 0 : v > most ? most : v;
        /// <summary>A name that is safe to show and to send: no colours, not too long, never empty.</summary>
        internal static string Nice(string s)
        {
            var b = new StringBuilder();
            foreach (char c in s ?? "") if (c >= ' ' && c != '<' && c != '>') b.Append(c);
            string t = b.ToString().Trim();
            if (t.Length > 24) t = t.Substring(0, char.IsHighSurrogate(t[23]) ? 23 : 24);
            return t.Length == 0 ? "Player" : t;
        }
        private static string MyUser() { var m = Me(); return Patch("name", Q(Nice(m.Name)), "code", Q(Code), "level", In(m.Level, 1000000).ToString(), "kills", In(m.Kills, 1000000000).ToString(), "awards", In(m.Awards, 10000).ToString(), "on", "true", "seen", Stamp); }
        private static string MyPart() { var m = Me(); return Patch("name", Q(Nice(m.Name)), "level", In(m.Level, 1000000).ToString(), "kills", In(m.Kills, 1000000000).ToString(), "week", In(m.Week, 100000).ToString(), "weekkills", In(m.WeekKills, 1000000).ToString(), "seen", Stamp); }
        private static string MyPlace() { var m = Me(); return m.Room == null ? Nothing : Patch("room", Q(Cut(m.Room, 48)), "map", Q(Cut(m.Map, 32))); }
        private static string Cut(string s, int most) => (s ?? "").Length > most ? s.Substring(0, most) : s ?? "";

        // ---- reading ----

        internal static Dictionary<string, object> Map(object o) => o as Dictionary<string, object> ?? new Dictionary<string, object>();
        private static string Str(Dictionary<string, object> d, string k) => d.TryGetValue(k, out var v) && v is string s ? s : "";
        private static double Num(Dictionary<string, object> d, string k) => d.TryGetValue(k, out var v) && v is double n ? n : 0;
        private static Person Read(string uid, object o)
        {
            var d = Map(o);
            return new Person { Uid = uid, Name = Nice(Str(d, "name")), Level = (int)Num(d, "level"), Kills = (int)Num(d, "kills"), Awards = (int)Num(d, "awards"), Week = (int)Num(d, "week"), WeekKills = (int)Num(d, "weekkills"), Seen = Num(d, "seen") };
        }
        private static int ByOn(Person a, Person b) => a.On != b.On ? (a.On ? -1 : 1) : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);

        // ---- coming in, and telling that I am here ----

        private const string Signs = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";       // no I, O, 0 and 1: they look the same
        internal const int CodeLong = 6;
        internal static bool Real(string code) { if (code == null || code.Length != CodeLong) return false; foreach (char c in code) if ((c < 'A' || c > 'Z') && (c < '2' || c > '9')) return false; return true; }
        /// <summary>The first time: a friend code that nobody has.</summary>
        private static void Enter(int left, Action<bool> then)
        {
            var b = new StringBuilder();
            for (int i = 0; i < CodeLong; i++) b.Append(Signs[Dice(Signs.Length)]);
            Code = b.ToString();
            Send("PATCH", "", Patch("users/" + Uid, MyUser(), "codes/" + Code, Q(Uid)), (r, _) =>
            {
                if (r == 200) { then(true); return; }
                Code = "";
                if (r == 401 && left > 0) Enter(left - 1, then); else then(false);
            });
        }

        /// <summary>Everything that has to be fresh, one after the other. full: the friends too.</summary>
        internal static void Beat(bool full, Action then)
        {
            void End(bool good) { Trouble = !good; if (good) Known = true; then?.Invoke(); }
            if (Code.Length == 0) { Enter(5, ok => { if (ok) Beat(full, then); else End(false); }); return; }
            Send("GET", "clanof/" + Uid, null, (r, o) =>
            {
                if (r != 200) { End(false); return; }
                string tag = o as string ?? "";
                if (tag.Length == 0) { Mine = null; Set(""); Rest(); return; }
                Send("GET", "members/" + tag, null, (r2, all) =>
                {
                    if (r2 != 200) { End(false); return; }
                    if (!Map(all).ContainsKey(Uid)) { Send("PUT", "clanof/" + Uid, Nothing, (_, __) => { Mine = null; Set(""); Rest(); }); return; }       // the clan has ended
                    Send("GET", "clans/" + tag, null, (r3, c) =>
                    {
                        if (r3 != 200) { End(false); return; }
                        Mine = Make(tag, c, all);
                        Set(tag);
                        Rest();
                    });
                });
            });
            void Rest()
            {
                var l = new List<string> { "users/" + Uid, MyUser(), "where/" + Uid, MyPlace() };
                if (Clan.Length > 0) { l.Add("members/" + Clan + "/" + Uid); l.Add(MyPart()); }
                Send("PATCH", "", Patch(l.ToArray()), (r, _) =>
                {
                    if (r == 401) { Code = ""; Enter(5, ok => End(ok)); return; }      // the database has lost me
                    if (r != 200) { End(false); return; }
                    Send("GET", "requests/" + Uid, null, (r2, o) =>
                    {
                        if (r2 == 200)
                        {
                            Wants.Clear();
                            foreach (var k in Map(o)) { Wants.Add(new Person { Uid = k.Key, Name = Nice(k.Value as string) }); if (told.Add("f" + k.Key)) Tell(Nice(k.Value as string) + " wants to be your friend. Look on the page Friends", false); }
                        }
                        Doors(() => { if (full) LoadFriends(() => End(true)); else End(true); });
                    });
                });
            }
        }
        private static void Set(string tag)
        {
            bool news = Known && tag != Clan;
            string was = Clan;
            Clan = tag;
            if (tag.Length > 0 && Asked.Length > 0) Asked = "";
            Joined?.Invoke(tag);
            if (news) Tell(tag.Length > 0 ? "You are in the clan " + tag + " now" : "You are not in the clan " + was + " any more", false);
        }
        private static Band Make(string tag, object clan, object members)
        {
            var b = new Band { Tag = tag, Owner = Str(Map(clan), "owner") };
            foreach (var m in Map(members)) b.In.Add(Read(m.Key, m.Value));
            b.In.Sort((x, y) => x.Uid == b.Owner ? -1 : y.Uid == b.Owner ? 1 : ByOn(x, y));
            return b;
        }
        /// <summary>Who wants to be let into my clan.</summary>
        private static void Doors(Action then)
        {
            if (!Chief) { Joins.Clear(); then(); return; }
            Send("GET", "asks/" + Clan, null, (r, o) =>
            {
                if (r == 200) { Joins.Clear(); foreach (var k in Map(o)) { var p = Read(k.Key, k.Value); Joins.Add(p); if (told.Add("c" + k.Key)) Tell(p.Name + " wants to join your clan. Look on the page My clan", false); } }
                then();
            });
        }

        // ---- friends ----

        private static void LoadFriends(Action then)
        {
            Send("GET", "friends/" + Uid, null, (r, o) =>
            {
                if (r != 200) { then(); return; }
                var ids = new List<string>(Map(o).Keys);
                var fresh = new List<Person>();
                void One(int i)
                {
                    if (i >= ids.Count) { fresh.Sort(ByOn); Friends.Clear(); Friends.AddRange(fresh); then(); return; }
                    string id = ids[i];
                    Send("GET", "users/" + id, null, (r2, u) =>
                    {
                        if (r2 == 200 && u == null) { Send("PATCH", "", Patch("friends/" + Uid + "/" + id, Nothing, "friends/" + id + "/" + Uid, Nothing), (_, __) => One(i + 1)); return; }      // he has deleted himself
                        if (r2 != 200) { var old = Friends.Find(p => p.Uid == id); if (old != null) fresh.Add(old); One(i + 1); return; }
                        var f = Read(id, u);
                        fresh.Add(f);
                        if (!f.On) { One(i + 1); return; }
                        Send("GET", "where/" + id, null, (r3, w) => { if (r3 == 200 && w != null) { f.Room = Nice(Str(Map(w), "room")); f.Map = Nice(Str(Map(w), "map")); } One(i + 1); });
                    });
                }
                One(0);
            });
        }
        internal static void AddFriend(string code, Action<bool> then)
        {
            code = (code ?? "").ToUpperInvariant();
            if (!Real(code)) { Tell("A friend code has 6 letters and numbers", true); then?.Invoke(false); return; }
            if (code == Code) { Tell("That is your own code", true); then?.Invoke(false); return; }
            Send("GET", "codes/" + code, null, (r, o) =>
            {
                string id = o as string;
                if (r != 200) { Lost(); then?.Invoke(false); return; }
                if (id == null) { Tell("Nobody has the code " + code, true); then?.Invoke(false); return; }
                if (Friends.Exists(f => f.Uid == id)) { Tell("You are friends already", false); then?.Invoke(true); return; }
                if (Wants.Exists(w => w.Uid == id)) { Accept(id, then); return; }
                Send("PUT", "requests/" + id + "/" + Uid, Q(Nice(Me().Name)), (r2, _) => { if (r2 == 200) Sent.Add(id); Tell(r2 == 200 ? "Asked. You are friends when the other one says yes" : r2 == 401 ? "That player can't be asked" : "No connection. Try again", r2 != 200); then?.Invoke(r2 == 200); });
            });
        }
        internal static void Accept(string id, Action<bool> then = null)
        {
            var p = Wants.Find(w => w.Uid == id);
            Send("PATCH", "", Patch("friends/" + Uid + "/" + id, "true", "friends/" + id + "/" + Uid, "true", "requests/" + Uid + "/" + id, Nothing), (r, _) =>
            {
                if (r == 200) { Wants.RemoveAll(w => w.Uid == id); told.Remove("f" + id); Tell("You and " + (p?.Name ?? "the other one") + " are friends now", false); LoadFriends(() => then?.Invoke(true)); }
                else { Lost(); then?.Invoke(false); }
            });
        }
        internal static void Decline(string id, bool block)
        {
            var p = new List<string> { "requests/" + Uid + "/" + id, Nothing };
            if (block) { p.Add("blocks/" + Uid + "/" + id); p.Add("true"); }
            Send("PATCH", "", Patch(p.ToArray()), (r, _) => { if (r != 200) { Lost(); return; } Wants.RemoveAll(w => w.Uid == id); told.Remove("f" + id); Tell(block ? "Blocked. This player can't ask you again" : "You said no", false); });
        }
        internal static void Unfriend(string id) =>
            Send("PATCH", "", Patch("friends/" + Uid + "/" + id, Nothing, "friends/" + id + "/" + Uid, Nothing), (r, _) => { if (r != 200) { Lost(); return; } Friends.RemoveAll(f => f.Uid == id); Tell("You are not friends any more", false); });
        private static void Lost() => Tell("No connection to the friends and clans. Try again", true);

        // ---- clans ----

        internal static bool Fits(string tag) { if (tag == null || tag.Length < 2 || tag.Length > 4) return false; foreach (char c in tag) if (c < 'A' || c > 'Z') return false; return true; }
        internal static void Found(string tag)
        {
            if (!Fits(tag)) { Tell("A clan name has 2 to 4 letters, without gaps", true); return; }
            if (Clan.Length > 0) { Tell("Leave your clan first", true); return; }
            Send("GET", "clans/" + tag, null, (r, o) =>
            {
                if (r != 200) { Lost(); return; }
                if (o != null) { Tell("There is a clan " + tag + " already. Ask to join it, or take another name", true); return; }
                Send("PATCH", "", Patch("clans/" + tag, Patch("owner", Q(Uid), "made", Stamp), "members/" + tag + "/" + Uid, MyPart(), "clanof/" + Uid, Q(tag)), (r2, _) =>
                {
                    if (r2 == 401) Tell("Somebody was faster: the name " + tag + " is taken", true); else if (r2 != 200) Lost();
                    else { Mine = new Band { Tag = tag, Owner = Uid }; Mine.In.Add(Myself()); Set(tag); LoadClans(null); }
                });
            });
        }
        private static Person Myself() { var m = Me(); return new Person { Uid = Uid, Name = Nice(m.Name), Level = m.Level, Kills = m.Kills, Week = m.Week, WeekKills = m.WeekKills, Seen = Now() }; }
        internal static void AskIn(string tag)
        {
            if (Clan.Length > 0) { Tell("Leave your clan first", true); return; }
            string before = Asked;
            if (before.Length > 0 && before != tag) Send("PUT", "asks/" + before + "/" + Uid, Nothing, (_, __) => { });
            Send("PUT", "asks/" + tag + "/" + Uid, Patch("name", Q(Nice(Me().Name)), "level", In(Me().Level, 1000000).ToString()), (r, _) =>
            {
                if (r == 200) { Asked = tag; Tell("Asked. You are in " + tag + " when its leader says yes", false); } else if (r == 401) Tell("That clan is not there any more", true); else Lost();
            });
        }
        internal static void AskNoMore() { string t = Asked; if (t.Length > 0) Send("PUT", "asks/" + t + "/" + Uid, Nothing, (r, _) => { if (r == 200) Asked = ""; else Lost(); }); }
        internal static void LetIn(Person p)
        {
            string tag = Clan;
            Send("PATCH", "", Patch("members/" + tag + "/" + p.Uid, Patch("name", Q(p.Name), "level", In(p.Level, 1000000).ToString()), "clanof/" + p.Uid, Q(tag), "asks/" + tag + "/" + p.Uid, Nothing), (r, _) =>
            {
                if (r == 200) { Gone(p); if (Mine != null) Mine.In.Add(p); Tell(p.Name + " is in your clan now", false); }
                else if (r == 401) { Tell(p.Name + " is in another clan already", true); Refuse(p, false); }
                else Lost();
            });
        }
        internal static void Refuse(Person p, bool say = true) => Send("PUT", "asks/" + Clan + "/" + p.Uid, Nothing, (r, _) => { if (r != 200) { Lost(); return; } Gone(p); if (say) Tell("You said no to " + p.Name, false); });
        private static void Gone(Person p) { Joins.RemoveAll(j => j.Uid == p.Uid); told.Remove("c" + p.Uid); }
        internal static void Kick(Person p) =>
            Send("PATCH", "", Patch("members/" + Clan + "/" + p.Uid, Nothing, "clanof/" + p.Uid, Nothing), (r, _) => { if (r != 200) { Lost(); return; } Mine?.In.RemoveAll(m => m.Uid == p.Uid); Tell(p.Name + " is out of your clan", false); });
        internal static void Lead(Person p) => Send("PUT", "clans/" + Clan + "/owner", Q(p.Uid), (r, _) => { if (r != 200) { Lost(); return; } if (Mine != null) Mine.Owner = p.Uid; Joins.Clear(); Tell(p.Name + " leads the clan now", false); });
        /// <summary>The leader hands the clan to the best of the others. Nobody left: the clan ends, and its name is free again.</summary>
        internal static void Leave(Action<bool> then = null)
        {
            string tag = Clan;
            if (tag.Length == 0) { then?.Invoke(true); return; }
            void Done(int r) { if (r == 200) { Mine = null; Set(""); Joins.Clear(); } else Lost(); then?.Invoke(r == 200); }
            Send("GET", "members/" + tag, null, (r0, all) =>
            {
                if (r0 != 200) { Done(r0); return; }
                Person next = null;
                foreach (var m in Map(all)) if (m.Key != Uid) { var p = Read(m.Key, m.Value); if (next == null || p.Kills > next.Kills) next = p; }
                var l = new List<string> { "clanof/" + Uid, Nothing };
                if (Chief && next == null) { l.AddRange(new[] { "clans/" + tag, Nothing, "members/" + tag, Nothing, "asks/" + tag, Nothing }); }
                else { l.AddRange(new[] { "members/" + tag + "/" + Uid, Nothing }); if (Chief) l.AddRange(new[] { "clans/" + tag + "/owner", Q(next.Uid) }); }
                Send("PATCH", "", Patch(l.ToArray()), (r, _) => Done(r));
            });
        }
        internal static void LoadClans(Action then) =>
            Send("GET", "clans", null, (r, c) =>
            {
                if (r != 200) { Trouble = true; then?.Invoke(); return; }
                Send("GET", "members", null, (r2, m) =>
                {
                    if (r2 == 200)
                    {
                        Clans.Clear();
                        var all = Map(m);
                        foreach (var k in Map(c)) Clans.Add(Make(k.Key, k.Value, all.TryGetValue(k.Key, out var v) ? v : null));
                        int week = Me().Week;
                        Clans.Sort((a, b) => WeekOf(b, week) != WeekOf(a, week) ? WeekOf(b, week).CompareTo(WeekOf(a, week)) : string.CompareOrdinal(a.Tag, b.Tag));
                    }
                    then?.Invoke();
                });
            });
        internal static int WeekOf(Band b, int week) { int n = 0; foreach (var p in b.In) if (p.Week == week) n += p.WeekKills; return n; }
        internal static long KillsOf(Band b) { long n = 0; foreach (var p in b.In) n += p.Kills; return n; }

        // ---- everything of me away again ----

        internal static void Delete(Action<bool> then) => Leave(ok =>
        {
            if (!ok) { then(false); return; }
            Send("GET", "friends/" + Uid, null, (r, o) =>
            {
                if (r != 200) { then(false); return; }
                var l = new List<string> { "users/" + Uid, Nothing, "where/" + Uid, Nothing };
                if (Code.Length > 0) { l.Add("codes/" + Code); l.Add(Nothing); }
                if (Asked.Length > 0) { l.Add("asks/" + Asked + "/" + Uid); l.Add(Nothing); }
                foreach (var f in Map(o).Keys) { l.Add("friends/" + Uid + "/" + f); l.Add(Nothing); l.Add("friends/" + f + "/" + Uid); l.Add(Nothing); }
                foreach (string s in Sent) { l.Add("requests/" + s + "/" + Uid); l.Add(Nothing); }
                foreach (var w in Wants) { l.Add("requests/" + Uid + "/" + w.Uid); l.Add(Nothing); }
                Send("GET", "blocks/" + Uid, null, (r1, no) =>
                {
                    foreach (var b in Map(no).Keys) { l.Add("blocks/" + Uid + "/" + b); l.Add(Nothing); }
                    Send("PATCH", "", Patch(l.ToArray()), (r2, _) => then(r2 == 200));
                });
            });
        });

        /// <summary>For Doggo Control: everyone who has switched this on. The database only tells it to the maker of the mod.</summary>
        internal static void LoadEveryone(Action then) =>
            Send("GET", "users", null, (r, o) => { EveryoneRefused = r == 401; if (r == 200) { Everyone.Clear(); foreach (var k in Map(o)) Everyone.Add(Read(k.Key, k.Value)); Everyone.Sort(ByOn); } then?.Invoke(); });

        // ---- what came back, as text, into things ----

        internal static object Parse(string s)
        {
            int i = 0;
            try { return Value(s ?? "null", ref i, 0); } catch { return null; }
        }
        private static void Gap(string s, ref int i) { while (i < s.Length && s[i] <= ' ') i++; }
        private static object Value(string s, ref int i, int deep)
        {
            if (deep > 20) throw new FormatException();
            Gap(s, ref i);
            char c = s[i];
            if (c == '{')
            {
                var d = new Dictionary<string, object>();
                i++; Gap(s, ref i);
                if (s[i] == '}') { i++; return d; }
                for (; ; )
                {
                    Gap(s, ref i);
                    string k = Text(s, ref i);
                    Gap(s, ref i);
                    if (s[i++] != ':') throw new FormatException();
                    d[k] = Value(s, ref i, deep + 1);
                    Gap(s, ref i);
                    char e = s[i++];
                    if (e == '}') return d;
                    if (e != ',') throw new FormatException();
                }
            }
            if (c == '[')
            {
                var l = new List<object>();
                i++; Gap(s, ref i);
                if (s[i] == ']') { i++; return l; }
                for (; ; ) { l.Add(Value(s, ref i, deep + 1)); Gap(s, ref i); char e = s[i++]; if (e == ']') return l; if (e != ',') throw new FormatException(); }
            }
            if (c == '"') return Text(s, ref i);
            int from = i;
            while (i < s.Length && ",]} \r\n\t".IndexOf(s[i]) < 0) i++;
            string w = s.Substring(from, i - from);
            return w == "true" ? true : w == "false" ? false : w == "null" ? null : (object)double.Parse(w, CultureInfo.InvariantCulture);
        }
        private static string Text(string s, ref int i)
        {
            if (s[i++] != '"') throw new FormatException();
            var b = new StringBuilder();
            while (s[i] != '"')
            {
                char c = s[i++];
                if (c != '\\') { b.Append(c); continue; }
                c = s[i++];
                if (c == 'u') { b.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber)); i += 4; }
                else b.Append(c == 'n' ? '\n' : c == 't' ? '\t' : c == 'r' ? '\r' : c == 'b' ? '\b' : c == 'f' ? '\f' : c);
            }
            i++;
            return b.ToString();
        }
    }
}
