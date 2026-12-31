// Keeps the mod up to date. When the game starts it reads one small file from this mod's own GitHub page: the newest version of the mod and of Doggo Maps, what these files must look like
// (SHA-256), and a few lines about what is new. If there is something new, a window opens (News.cs): you tick what you want, or press Not now. Nothing is loaded before that.
// Then it comes in the background and is put into BepInEx, folder plugins, next to the old one. BepInEx always takes the newest, so it is there the next time the game starts, and then the
// old one is removed. Only Doggo Maps, if they were not there at all, are started at once. Nothing about you is sent, and a file that does not look exactly as it must is thrown away.
// The looking can be switched off in the menu.
using System;
using System.Collections;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using AoQShared;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Networking;

namespace DoggoLeveling
{
    internal static class Updater
    {
        private const string Home = "https://raw.githubusercontent.com/dancom1989999-boop/doggoleveling/main/", Dll = "DoggoLeveling.dll",
            Fresh = "https://api.github.com/repos/dancom1989999-boop/doggoleveling/contents/update.txt";      // the page above shows an old list for up to five minutes, this one does not
        private static ConfigEntry<bool> on;
        private static bool running;
        private static MonoBehaviour owner;
        private static string status = "";

        internal static bool Wanted() => on != null && on.Value;
        internal static void Set(bool yes) { on.Value = yes; if (yes) Look(owner); else if (status.StartsWith("GitHub", StringComparison.Ordinal)) status = ""; }
        internal static string Status() => status != "" ? status : Wanted() ? "You have " + ModInfo.Version + "." : "It never looks for new versions.";

        internal static void Init(MonoBehaviour me)
        {
            owner = me;
            on = Plugin.Cfg.Bind("Updates", "Automatic", true, "Looks on the GitHub page of this mod for a newer version when the game starts, and asks if you want it.");
            try { Clean(Dll, Mine, new System.Version(ModInfo.Version)); } catch (Exception e) { Safe.Log.LogInfo("Updates: an old file stays for now: " + e.Message); }
            wantMaps = Plugin.Cfg.Bind("Updates", "DoggoMaps", true, "Doggo Maps, the better maps of this mod, is ticked in the window with the updates.");
            if (on.Value) Look(me);
        }
        internal static void Look(MonoBehaviour me) { if (!running && me != null) me.StartCoroutine(Again()); }
        /// <summary>When the game starts, and every quarter of an hour while you play.</summary>
        private static IEnumerator Again()
        {
            running = true;
            yield return new WaitForSecondsRealtime(3f);
            while (Wanted())
            {
                if (!asks && !busy) { looked = Time.unscaledTime; yield return Work(); Safe.Log?.LogInfo("Updates: " + Status() + " " + MapsStatus()); }
                yield return new WaitForSecondsRealtime(900f);
            }
            running = false;
        }

        private static string Mine => typeof(Updater).Assembly.Location;
        internal static bool Newer(string a, string b) => System.Version.TryParse(a, out System.Version x) && System.Version.TryParse(b, out System.Version y) && x > y;

        /// <summary>Older copies of a mod, now that this one is running. Only files with exactly this name and an older version.</summary>
        private static void Clean(string name, string mine, System.Version now)
        {
            if (string.IsNullOrEmpty(mine)) return;
            foreach (var f in Directory.GetFiles(BepInEx.Paths.PluginPath, name, SearchOption.AllDirectories))
            {
                if (string.Equals(Path.GetFullPath(f), Path.GetFullPath(mine), StringComparison.OrdinalIgnoreCase)) continue;
                var v = System.Reflection.AssemblyName.GetAssemblyName(f).Version;
                if (new System.Version(v.Major, v.Minor, v.Build) >= now) continue;
                File.Delete(f);
                var d = Path.GetDirectoryName(f);
                if (Directory.GetFileSystemEntries(d).Length == 0) Directory.Delete(d);
                Safe.Log.LogInfo("Updates: the old " + name + " " + v.ToString(3) + " is gone");
            }
        }

        /// <summary>To try an update before it is on GitHub: a folder "test" beside the mod, with an update.txt and the files. Then only that folder is read.</summary>
        private static string TestPage()
        {
            string d = string.IsNullOrEmpty(Mine) ? "" : Path.Combine(Path.GetDirectoryName(Mine), "test");
            return d != "" && File.Exists(Path.Combine(d, "update.txt")) ? new Uri(d + Path.DirectorySeparatorChar).AbsoluteUri : null;
        }
        private static string From => TestPage() ?? Home;
        private static bool Failed(UnityWebRequest r) => r.isNetworkError || r.isHttpError;
        private static string wrong;                             // null: the last file is where it belongs
        private const string MapsDll = "DoggoMaps.dll";
        private static ConfigEntry<bool> wantMaps;
        private static string mapsStatus = "";
        internal static bool MapsWanted() => wantMaps != null && wantMaps.Value;
        internal static string MapsStatus() => mapsStatus != "" ? mapsStatus : Maps.Here ? "You have Doggo Maps " + Maps.Version + "." : "You can get it in the menu: Settings, Updates.";

        // ---- the window: what is new, with a box to tick for each part ----

        private static string[] list = new string[0];
        private static readonly int[] at = new int[2];           // where each part begins in the list: the mod, the maps
        private static readonly bool[] offered = new bool[2], ticked = new bool[2];
        private static readonly long[] sizes = new long[2];
        private static readonly string[] waiting = { "", "" };   // these versions are here already, for the next start
        private static readonly int[] percent = { -1, -1 };      // how much of it is loaded, -1: it is not being loaded
        private static bool asks, busy, told, mapsCame;
        private static string refused = "", trouble = "";        // Not now: not asked for again before the next start. trouble: why the last one could not be loaded
        internal const string Page = "updates";

        internal static bool Asks => asks;
        internal static bool Offered(int i) => asks && offered[i];
        internal static bool Ticked(int i) => ticked[i];
        internal static string New(int i) => waiting[i] != "" && !Offered(i) ? waiting[i] : at[i] < list.Length ? list[at[i]] : "";
        internal static int Mb(int i) => Mathf.Max(1, Mathf.RoundToInt(sizes[i] / 1000000f));
        internal static int Percent(int i) => percent[i];
        /// <summary>It is here, for the next start.</summary>
        internal static bool Ready(int i) => waiting[i] != "";
        /// <summary>It is loaded after the other one.</summary>
        internal static bool Comes(int i) => busy && offered[i] && ticked[i] && percent[i] < 0 && waiting[i] == "";
        /// <summary>The maps were fetched for the first time, and they have started already.</summary>
        internal static bool MapsCame => mapsCame;
        internal static string Trouble => trouble;
        /// <summary>There is something new, and the window about it (News.cs) has not been open yet.</summary>
        internal static bool Waits => asks && !told;
        internal static void Told() => told = true;
        /// <summary>The window said that it is here, or that it went wrong, and was closed.</summary>
        internal static void Seen() { mapsCame = false; trouble = ""; }
        internal static string About(int i) => $"{Mb(i)} MB. " + (i == 0 ? "You have " + ModInfo.Version + "." : Maps.Here ? "You have " + Maps.Version + "." : "The better maps. You don't have them yet.");
        private static string Both => (offered[0] ? New(0) : "-") + " " + (offered[1] ? New(1) : "-");
        /// <summary>The lines about what is new, as plain text.</summary>
        internal static string News()
        {
            int n = Array.IndexOf(list, "news") + 1;
            var b = new System.Text.StringBuilder();
            for (int i = 0; n > 0 && i < 6 && n + i < list.Length && list[n + i].Trim() != ""; i++)
            {
                string t = list[n + i].Replace("<", "").Replace(">", "");
                b.Append(i > 0 ? "\n" : "").Append("- ").Append(t.Length > 100 ? t.Substring(0, 100) : t);
            }
            return b.ToString();
        }
        internal static void Tick(int i, bool yes)
        {
            ticked[i] = yes;
            if (!offered[0] || !offered[1] || !ticked[1] || ticked[0]) return;      // the maps are made for the mod they came out with
            if (i == 1) ticked[0] = true; else ticked[1] = false;
            Plugin.Say("The new Doggo Maps needs the new DoggoLeveling too", true);
        }
        internal static void NotNow() { if (!asks) return; asks = false; refused = Both; }
        internal static void Get()
        {
            if (!asks) return;
            if (!(offered[0] && ticked[0]) && !(offered[1] && ticked[1])) { Plugin.Say("Tick something first, or press Not now", true); return; }
            if (offered[1]) wantMaps.Value = ticked[1];          // without the maps: then it does not ask for them alone again
            asks = false;
            trouble = "";
            if (!QuestMenu.News.Shown) Plugin.Say("It is loaded in the background. You can go on playing", true);
            owner.StartCoroutine(Bring());
        }
        private static float looked = -999f;
        private static bool inRoom;
        /// <summary>You come into a server: it looks again, if the last time was a while ago.</summary>
        internal static void SlowTick()
        {
            bool now = Photon.Pun.PhotonNetwork.InRoom;
            if (now && !inRoom && Wanted() && !asks && !busy && owner != null && Time.unscaledTime > looked + 120f) { looked = Time.unscaledTime; owner.StartCoroutine(Work()); }
            inRoom = now;
        }
        internal static void LookNow() { refused = ""; if (!asks && !busy) owner.StartCoroutine(Work()); }

        /// <summary>Only if the window about it (News.cs) can't be drawn: the page of the menu opens by itself, once for each thing that is new. Not while you play with others.</summary>
        internal static void Show()
        {
            if (!asks || told || Board.Ready) return;
            if (Photon.Pun.PhotonNetwork.InRoom) { if (!said) { said = true; Plugin.Say("Something new is out. See the menu: Settings, Updates", true); } return; }
            if (AoQMM.ModMenu.IsOpen || Camera.main == null) return;
            told = true;
            AoQMM.ModMenu.Open(ModInfo.Guid, Page);
        }
        private static bool said;

        /// <summary>Reads the list, and says what of it is new.</summary>
        private static IEnumerator Work()
        {
            busy = true;
            string[] l = null;
            for (int k = TestPage() != null ? 1 : 0; k < 2 && l == null; k++)             // first the one that is never old, then the page itself
                using (var r = UnityWebRequest.Get(k == 0 ? Fresh : From + "update.txt"))
                {
                    if (k == 0) r.SetRequestHeader("Accept", "application/vnd.github.raw");
                    r.timeout = 20;
                    yield return r.SendWebRequest();
                    if (Failed(r)) continue;
                    l = r.downloadHandler.text.Replace("\r", "").Split('\n');
                }
            busy = false;
            Judge(l);
        }
        private static void Judge(string[] l)
        {
            if (l == null) { status = "GitHub could not be reached."; return; }
            // the version, the name of the file, its SHA-256, its size. Then "maps" and the same four lines for Doggo Maps, then "news" and what is new
            if (!Good(l, 0, out long size)) { status = "The list of versions could not be read."; return; }
            list = l;
            at[0] = 0; sizes[0] = size;
            offered[0] = Newer(l[0], waiting[0] != "" ? waiting[0] : ModInfo.Version);
            int m = Array.IndexOf(l, "maps", 4) + 1;
            offered[1] = m > 4 && Good(l, m, out size) && Newer(l[m], waiting[1] != "" ? waiting[1] : Maps.Here ? Maps.Version : "0.0.0");
            if (m > 4) { at[1] = m; sizes[1] = size; }
            ticked[0] = offered[0];
            ticked[1] = offered[1] && (Maps.Here || MapsWanted());
            if (!offered[0] && !ticked[1]) offered[1] = false;   // only the maps, and you did not want them
            if (offered[0]) status = "Version " + l[0] + " is out."; else if (waiting[0] == "") status = "You have the newest version, " + ModInfo.Version + ".";
            if (offered[1]) mapsStatus = Maps.Here ? "Doggo Maps " + l[m] + " is out." : "";
            if (!offered[0] && !offered[1] || Both == refused) return;
            asks = true;
            told = said = false;
        }

        /// <summary>You said yes: what is ticked is loaded.</summary>
        private static IEnumerator Bring()
        {
            busy = true;
            string v = New(0), dll = Path.Combine(Path.Combine(BepInEx.Paths.PluginPath, "DoggoLeveling-" + v), Dll);
            if (offered[0] && ticked[0])
            {
                wrong = null;
                status = "Version " + v + " is being loaded..";
                if (!File.Exists(dll)) yield return Fetch(list, 0, dll, Dll);
                if (wrong != null) { trouble = status = "Version " + v + " could not be loaded: " + wrong + "."; Safe.Log.LogWarning("Updates: " + status); }
                else { waiting[0] = v; status = "Version " + v + " is ready. Start the game again to use it."; }
            }
            if (offered[1] && ticked[1])
            {
                wrong = null;
                v = New(1);
                dll = Path.Combine(Path.Combine(BepInEx.Paths.PluginPath, "DoggoMaps-" + v), MapsDll);
                mapsStatus = "Doggo Maps " + v + " is being loaded..";
                if (!File.Exists(dll)) yield return Fetch(list, 1, dll, MapsDll);
                if (wrong != null) { mapsStatus = "Doggo Maps could not be loaded: " + wrong + "."; trouble += (trouble != "" ? " " : "") + mapsStatus; Safe.Log.LogWarning("Updates: " + mapsStatus); }
                // a newer DoggoLeveling waits for the next start, or there are older maps already: then these are for the next start too
                else if (!Maps.Here && waiting[0] == "" && Start(dll)) { mapsStatus = ""; mapsCame = true; }
                else { waiting[1] = v; mapsStatus = "Doggo Maps " + v + " is ready. Start the game again to use it."; }
            }
            percent[0] = percent[1] = -1;
            busy = false;
        }

        private static bool Good(string[] l, int at, out long size)
        {
            size = 0;
            return l.Length >= at + 4 && System.Version.TryParse(l[at], out _) && l[at + 2].Length == 64 && l[at + 1].IndexOfAny(new[] { '/', '\\', ':' }) < 0 && l[at + 1].EndsWith(".zip", StringComparison.Ordinal) && long.TryParse(l[at + 3], out size) && size > 0;
        }

        /// <summary>Loads one of the files of the list (0 = the mod, 1 = the maps) and takes the mod out of it. wrong says how it went.</summary>
        private static IEnumerator Fetch(string[] l, int which, string to, string dll)
        {
            int from = at[which];
            long size = sizes[which];
            string part = Path.Combine(BepInEx.Paths.CachePath, dll + ".update.part");
            percent[which] = 0;
            using (var r = new UnityWebRequest(From + l[from + 1], "GET", new DownloadHandlerFile(part), null))
            {
                var go = r.SendWebRequest();
                while (!go.isDone) { percent[which] = Mathf.Clamp((int)(r.downloadedBytes * 100 / (ulong)size), 0, 99); yield return null; }
                if (Failed(r)) { wrong = "GitHub could not be reached"; percent[which] = -1; yield break; }
            }
            percent[which] = 99;
            var put = Task.Run(() => Put(part, l[from + 2], size, Path.GetDirectoryName(to), to));
            while (!put.IsCompleted) yield return null;
            wrong = put.IsFaulted ? put.Exception.InnerException.Message : put.Result;
            percent[which] = -1;
        }

        /// <summary>Starts Doggo Maps while the game runs, the first time it is fetched. Later BepInEx does it.</summary>
        private static bool Start(string file)
        {
            try
            {
                var t = System.Reflection.Assembly.LoadFrom(file).GetType("DoggoLeveling.MapsPlugin");
                return t != null && (bool)t.GetMethod("Begin").Invoke(null, null);
            }
            catch (Exception e) { Safe.Log.LogWarning("Updates: Doggo Maps waits for the next start: " + e); return false; }
        }

        /// <summary>Doggo Maps has started: older copies of it are not needed any more.</summary>
        internal static void CleanMaps(string mine)
        {
            try { Clean(MapsDll, mine, new System.Version(Maps.Version)); } catch (Exception e) { Safe.Log.LogInfo("Updates: an old file stays for now: " + e.Message); }
        }

        /// <summary>Checks the file and takes the mod out of it. Null: all is well.</summary>
        internal static string Put(string zip, string sha, long size, string folder, string dll)
        {
            try
            {
                var b = File.ReadAllBytes(zip);
                if (b.Length != size) return "it has the wrong size";
                using (var h = SHA256.Create()) if (!string.Equals(BitConverter.ToString(h.ComputeHash(b)).Replace("-", ""), sha, StringComparison.OrdinalIgnoreCase)) return "it is not the file it should be";
                var d = FromZip(b, Path.GetFileName(dll));
                if (d == null) return "the mod is not in it";
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(dll + ".part", d);
                File.Move(dll + ".part", dll);
                return null;
            }
            finally { try { File.Delete(zip); } catch (Exception) { } }
        }

        /// <summary>One file out of a zip, found by its name in the list at the end.</summary>
        internal static byte[] FromZip(byte[] z, string name)
        {
            int end = z.Length - 22;
            while (end >= 0 && BitConverter.ToUInt32(z, end) != 0x06054b50) end--;
            if (end < 0) return null;
            int many = BitConverter.ToUInt16(z, end + 10), at = BitConverter.ToInt32(z, end + 16);
            for (int i = 0; i < many; i++)
            {
                if (BitConverter.ToUInt32(z, at) != 0x02014b50) return null;
                int how = BitConverter.ToUInt16(z, at + 10), packed = BitConverter.ToInt32(z, at + 20), whole = BitConverter.ToInt32(z, at + 24), nl = BitConverter.ToUInt16(z, at + 28), xl = BitConverter.ToUInt16(z, at + 30), cl = BitConverter.ToUInt16(z, at + 32), local = BitConverter.ToInt32(z, at + 42);
                string n = System.Text.Encoding.UTF8.GetString(z, at + 46, nl).Replace('\\', '/');
                at += 46 + nl + xl + cl;
                if (n != name && !n.EndsWith("/" + name, StringComparison.Ordinal)) continue;
                int data = local + 30 + BitConverter.ToUInt16(z, local + 26) + BitConverter.ToUInt16(z, local + 28);
                var p = new byte[packed];
                Buffer.BlockCopy(z, data, p, 0, packed);
                return how == 0 ? p : how == 8 ? Inflater.All(p, whole) : null;
            }
            return null;
        }
    }
}
