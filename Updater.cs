// Keeps the mod up to date by itself. When the game starts it reads one small file from this mod's own GitHub page: the newest version, its file, and what that file must look like (SHA-256).
// If there is a newer one, it is loaded in the background and put into BepInEx, folder plugins, next to the old one. BepInEx always takes the newest, so it is there the next time the
// game starts, and then the old one is removed. Nothing is sent, and a file that does not look exactly as it must is thrown away. It can be switched off in the menu.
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
        internal static void Set(bool yes) { on.Value = yes; if (yes) Look(owner); else if (!ready) status = ""; }
        internal static string Status() => status != "" ? status : Wanted() ? "You have " + ModInfo.Version + "." : "It never looks for new versions.";

        internal static void Init(MonoBehaviour me)
        {
            owner = me;
            on = Plugin.Cfg.Bind("Updates", "Automatic", true, "Looks on the GitHub page of this mod for a newer version when the game starts, loads it in the background, and uses it the next time the game starts.");
            try { Clean(); } catch (Exception e) { Safe.Log.LogInfo("Updates: an old file stays for now: " + e.Message); }
            if (on.Value) Look(me);
        }
        internal static void Look(MonoBehaviour me) { if (!running && me != null) me.StartCoroutine(Again()); }
        private static bool ready;
        /// <summary>When the game starts, and every quarter of an hour while you play.</summary>
        private static IEnumerator Again()
        {
            running = true;
            yield return new WaitForSecondsRealtime(8f);
            while (!ready && Wanted())
            {
                yield return Work();
                Safe.Log?.LogInfo("Updates: " + status);
                if (!ready) yield return new WaitForSecondsRealtime(900f);
            }
            running = false;
        }

        private static string Mine => typeof(Updater).Assembly.Location;
        internal static bool Newer(string a, string b) => System.Version.TryParse(a, out System.Version x) && System.Version.TryParse(b, out System.Version y) && x > y;

        /// <summary>Older copies of this mod, now that this one is running. Only files with exactly this name and an older version.</summary>
        private static void Clean()
        {
            string mine = Mine;
            if (string.IsNullOrEmpty(mine)) return;
            foreach (var f in Directory.GetFiles(BepInEx.Paths.PluginPath, Dll, SearchOption.AllDirectories))
            {
                if (string.Equals(Path.GetFullPath(f), Path.GetFullPath(mine), StringComparison.OrdinalIgnoreCase)) continue;
                var v = System.Reflection.AssemblyName.GetAssemblyName(f).Version;
                if (v >= typeof(Updater).Assembly.GetName().Version) continue;
                File.Delete(f);
                var d = Path.GetDirectoryName(f);
                if (Directory.GetFileSystemEntries(d).Length == 0) Directory.Delete(d);
                Safe.Log.LogInfo("Updates: the old version " + v.ToString(3) + " is gone");
            }
        }

        private static IEnumerator Work()
        {
            string[] l = null;
            for (int k = 0; k < 2 && l == null; k++)         // first the one that is never old, then the page itself
                using (var r = UnityWebRequest.Get(k == 0 ? Fresh : Home + "update.txt"))
                {
                    if (k == 0) r.SetRequestHeader("Accept", "application/vnd.github.raw");
                    r.timeout = 20;
                    yield return r.SendWebRequest();
                    if (r.isNetworkError || r.isHttpError) continue;
                    l = r.downloadHandler.text.Replace("\r", "").Split('\n');
                }
            if (l == null) { status = "GitHub could not be reached."; yield break; }
            // the version, the name of the file, its SHA-256, its size
            if (l.Length < 4 || l[2].Length != 64 || l[1].IndexOfAny(new[] { '/', '\\', ':' }) >= 0 || !l[1].EndsWith(".zip", StringComparison.Ordinal) || !long.TryParse(l[3], out var size)) { status = "The list of versions could not be read."; yield break; }
            if (!Newer(l[0], ModInfo.Version)) { status = "You have the newest version, " + ModInfo.Version + "."; yield break; }
            string to = Path.Combine(BepInEx.Paths.PluginPath, "DoggoLeveling-" + l[0]), dll = Path.Combine(to, Dll), part = Path.Combine(BepInEx.Paths.CachePath, "DoggoLeveling-update.part");
            if (File.Exists(dll)) { status = "Version " + l[0] + " is ready. Start the game again to use it."; ready = true; yield break; }
            status = "Version " + l[0] + " is being loaded..";
            Plugin.Say("DoggoLeveling " + l[0] + " is out. It is being loaded in the background");
            using (var r = new UnityWebRequest(Home + l[1], "GET", new DownloadHandlerFile(part), null))
            {
                yield return r.SendWebRequest();
                if (r.isNetworkError || r.isHttpError) { status = "Version " + l[0] + " could not be loaded. The next start tries again."; yield break; }
            }
            var put = Task.Run(() => Put(part, l[2], size, to, dll));
            while (!put.IsCompleted) yield return null;
            string wrong = put.IsFaulted ? put.Exception.InnerException.Message : put.Result;
            if (wrong != null) { status = "Version " + l[0] + " could not be used: " + wrong; Safe.Log.LogWarning("Updates: " + status); }
            else { status = "Version " + l[0] + " is ready. Start the game again to use it."; ready = true; Plugin.Show("DoggoLeveling " + l[0] + " is ready. You get it the next time you start the game"); }
        }

        /// <summary>Checks the file and takes the mod out of it. Null: all is well.</summary>
        internal static string Put(string zip, string sha, long size, string folder, string dll)
        {
            try
            {
                var b = File.ReadAllBytes(zip);
                if (b.Length != size) return "it has the wrong size";
                using (var h = SHA256.Create()) if (!string.Equals(BitConverter.ToString(h.ComputeHash(b)).Replace("-", ""), sha, StringComparison.OrdinalIgnoreCase)) return "it is not the file it should be";
                var d = FromZip(b, Dll);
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
