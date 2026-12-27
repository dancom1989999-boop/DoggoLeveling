// Games that only the host of a room can start.
//
// Titan games use the game's own titans and bosses, so everyone can play along, with or without a mod.
// Player games are judged on the host's machine, which sees where everyone is. Players take part if they have DoggoLeveling
// (or Doggo Extras) with party games on; tag and hide and seek can include players without a mod.
// In blade fights each player's own machine takes the damage (Link.cs), so nobody is hurt who hasn't joined.
using System;
using System.Collections.Generic;
using System.Text;
using BepInEx.Configuration;
using Photon.Pun;
using UnityEngine;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using PunPlayer = Photon.Realtime.Player;
using Random = UnityEngine.Random;

namespace DoggoLeveling
{
    internal static class Games
    {
        private const string Waves = "Wave survival", Rush = "Boss rush", Rain = "Titan rain", Horde = "Horde", Sizes = "Size rounds",
            Tag = "Tag", Hide = "Hide and seek", Flags = "Capture the flag", Fight = "Blade fight", Teams = "Team blade fight", Ball = "Dodgeball", Guns = "Paintball";
        internal static readonly string[] Names = { Waves, Rush, Rain, Horde, Sizes, Tag, Hide, Flags, Fight, Teams, Ball, Guns };
        private static readonly string[] About =
        {
            "Bigger and bigger waves of titans, with a boss every few waves.",
            "One boss after another.",
            "Titans fall from the sky.",
            "As many titans as you set, all the time.",
            "All titans change size every round, from tiny to giant.",
            "Whoever is it must touch someone. Points for not being it.",
            "One player seeks after 30 seconds. Whoever is found seeks too.",
            "Two teams, in the flag arena. Bring their flag to your base while your own is home. In your half you can knock them out by touching them.",
            "Everyone against everyone with blades.",
            "Two teams with blades.",
            "In the gym. Hit the other team with a ball, or catch theirs. Last team standing wins the round.",
            "On the paintball map, with paint guns. A hit sends you back to your base and gives the other team a point."
        };
        private static readonly string[] SizeNames = { "Tiny", "Small", "Normal", "Big", "Giant" };
        private static readonly float[] SizeValues = { 0.5f, 1f, 2.2f, 5f, 9f };
        private const float Touch = 2.5f;

        internal static ConfigEntry<int> HordeSize, WaveBoss, Minutes, FightHealth, DodgeLives, DodgeRounds;
        internal static ConfigEntry<bool> Events, Everyone;
        internal static int Pick;
        private static string running, eventName;
        private static int wave, left, size = 2;
        private static float next, waveEnds, nextEvent, eventEnds, nextSpawn;
        private static bool eventHorde, eventGiants;
        private static readonly List<GameObject> mine = new List<GameObject>();
        private static readonly Dictionary<int, float> seen = new Dictionary<int, float>();
        private static readonly HashSet<int> sized = new HashSet<int>();

        private static float ends, seekAt, safeUntil;
        private static int it = -1;
        private static readonly HashSet<int> seekers = new HashSet<int>();
        private static readonly Dictionary<int, int> team = new Dictionary<int, int>(), score = new Dictionary<int, int>();
        private static readonly int[] caps = new int[2];

        internal static bool Host => PhotonNetwork.InRoom && PhotonNetwork.IsMasterClient;
        /// <summary>The game's own spawner waits.</summary>
        internal static bool OwnSpawns => running == Waves || running == Rush;
        internal static bool Running => running != null || eventName != null;
        internal static bool FromSky => running == Rain;
        private static bool PlayerGame => running == Tag || running == Hide || running == Flags || running == Fight || running == Teams || running == Ball || running == Guns;
        private static bool GymGame(string game) => game == Flags || game == Ball || game == Guns;
        private static string Map(string game) => game == Guns ? "paint" : game == Flags ? "flags" : "gym";
        /// <summary>A game that uses the gym is on, so the hoops don't count.</summary>
        internal static bool UsesGym => running != null && GymGame(running);
        private static string waiting;                   // starts when the gym is there
        private static float waitEnds, nextRound;

        internal static void Init()
        {
            var c = Plugin.Cfg;
            HordeSize = c.Bind("Games", "HordeSize", 35, new ConfigDescription("Titans at once in Horde and Titan rain. Too many slows the game down for everyone.", new AcceptableValueRange<int>(10, 80)));
            WaveBoss = c.Bind("Games", "BossEveryWaves", 5, new ConfigDescription("Wave survival: a boss every this many waves.", new AcceptableValueRange<int>(1, 20)));
            Minutes = c.Bind("Games", "Minutes", 5, new ConfigDescription("Length of tag, hide and seek, flags and blade fights.", new AcceptableValueRange<int>(1, 30)));
            FightHealth = c.Bind("Games", "FightHealth", 3, new ConfigDescription("Blade fights: hits before you are out.", new AcceptableValueRange<int>(1, 20)));
            DodgeLives = c.Bind("Games", "DodgeballLives", 1, new ConfigDescription("Dodgeball: hits before you are out.", new AcceptableValueRange<int>(1, 5)));
            DodgeRounds = c.Bind("Games", "DodgeballRounds", 3, new ConfigDescription("Dodgeball: rounds to win.", new AcceptableValueRange<int>(1, 9)));
            Everyone = c.Bind("Games", "IncludePlayersWithoutMod", false, "Tag and hide and seek: also count players without a mod. They don't see any messages, so tell them.");
            Events = c.Bind("Games", "RandomEvents", false, "A random event every 4 minutes: all crawlers, all abnormals, a surprise boss, giants or a rush of titans.");
        }

        internal static void Clear()                     // a new level
        {
            running = waiting = null;
            Dodge.Clear();
            Paintball.Clear();
            Ctf.Clear();
            people = new NetworkAssign[0];
            nextPeople = 0f;
            Reset();
        }

        private static void Reset()
        {
            wave = left = 0;
            size = 2;
            next = waveEnds = nextEvent = nextSpawn = 0f;
            mine.Clear(); sized.Clear(); seen.Clear();
            seekers.Clear(); team.Clear(); score.Clear();
            caps[0] = caps[1] = 0;
            EndEvent();
        }

        internal static string Describe() => About[Pick];

        internal static string Status()
        {
            if (!PhotonNetwork.InRoom) return "You are not in a server";
            if (!Host) return "Only the host can start a game";
            string s = waiting != null ? "Opening the map..." : running == null ? "No game running" : running == Waves ? $"Wave {wave}, {left} titans left" : running == Rush ? $"Boss {wave}"
                : running == Sizes ? SizeNames[size] + " titans" : PlayerGame ? running == Flags ? $"{running}. {Scores()}" : $"{running}, {Mathf.Max(0f, ends - Time.time):0} s left. {Scores()}" : running;
            return eventName != null ? s + ". Event: " + eventName : s;
        }

        // ---- start and stop ----

        internal static void Start()
        {
            if (!Host) { Plugin.Say("Only the host of a server can start games", true); return; }
            string pick = Names[Pick];
            List<PunPlayer> l = null;
            if (Pick >= 5)
            {
                l = Players(Everyone.Value && (pick == Tag || pick == Hide));
                if (l.Count < 2)
                {
                    Plugin.Say(Link.ExtrasHere && !Link.Playing(PhotonNetwork.LocalPlayer) ? "Switch on Join Party Games in Doggo Extras first" : "Needs at least 2 players who have the mod", true);
                    return;
                }
                if (GymGame(pick))
                {
                    int needs = pick == Flags ? 26 : pick == Guns ? 21 : 19;
                    l.RemoveAll(p => !HasGym(p, needs));
                    if (l.Count < 2) { Plugin.Say($"Needs at least 2 players with DoggoLeveling 1.{needs}.0 or newer", true); return; }
                    if (!Gym.Here || Gym.Kind != Map(pick))
                    {
                        waiting = pick;
                        waitEnds = Time.time + 12f;
                        Gym.Open(Map(pick));
                        return;
                    }
                }
            }
            waiting = null;
            if (running != null) Stop(null);
            Reset();
            running = pick;
            if (l == null)
            {
                next = Time.time + 5f;
                Link.Announce(running + " starts in 5 seconds");
                return;
            }
            ends = Time.time + Minutes.Value * 60f;
            safeUntil = Time.time + 5f;
            for (int i = l.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); var x = l[i]; l[i] = l[j]; l[j] = x; }
            if (running == Tag)
            {
                it = l[0].ActorNumber;
                Link.Announce($"Tag! {Name(it)} is it");
            }
            else if (running == Hide)
            {
                seekers.Add(l[0].ActorNumber);
                seekAt = Time.time + 30f;
                Link.Announce($"Hide! {Name(l[0].ActorNumber)} seeks in 30 seconds");
            }
            else
            {
                var names = new[] { new List<string>(), new List<string>() };
                for (int i = 0; i < l.Count; i++) { team[l[i].ActorNumber] = i % 2; names[i % 2].Add(Plugin.Clean(l[i].NickName)); }
                if (UsesGym) { Gym.Score(0, 0); safeUntil = Time.time + 6f; }
                if (running == Flags || running == Guns) Gym.Spots(team);
                if (running == Guns || running == Flags && Ctf.Guns.Value) Paintball.Begin(team);
                if (running == Flags) Ctf.Begin(team, Minutes.Value);
                if (running == Ball) Dodge.Begin(team);
                nextRound = 0f;
                Link.Announce(running == Fight ? "Blade fight! Everyone for themselves"
                    : $"Red: {string.Join(", ", names[0].ToArray())} | Blue: {string.Join(", ", names[1].ToArray())}");
            }
            Publish();
        }

        internal static void Stop(string why)
        {
            if (running == null && eventName == null) return;
            bool players = PlayerGame;
            string s = players && !(running == Flags && why == flagsText) ? Scores() : "";
            running = null;
            if (Host) { Dodge.End(); Paintball.End(); Ctf.End(); }
            Spawner.DismissBosses();
            Reset();
            if (!Host) return;
            if (players) Publish();
            if (why != null) Link.Announce(s.Length > 0 ? $"{why}. {s}" : why);
        }

        /// <summary>Blade fights need rules every player's machine can read: health (0 = off) and the teams.</summary>
        private static void Publish()
        {
            var sb = new StringBuilder();
            if (running == Teams) foreach (var kv in team) sb.Append(kv.Key).Append(':').Append(kv.Value).Append(',');
            PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable
                { { Link.FightKey, running == Fight || running == Teams ? FightHealth.Value : 0 }, { Link.TeamKey, sb.ToString() } });
        }

        // ---- upkeep, twice a second ----

        internal static void SlowTick()
        {
            if (!Host)
            {
                waiting = null;
                if (running != null || eventName != null) { running = null; Reset(); }
                return;
            }
            if (waiting != null)
            {
                if (Gym.Here && Gym.Kind == Map(waiting)) { Pick = Array.IndexOf(Names, waiting); waiting = null; Start(); }
                else if (Time.time > waitEnds) { waiting = null; Plugin.Say("The map could not be opened", true); }
            }
            EventTick();
            if (running == null || Time.time < next) return;
            switch (running)
            {
                case Waves: WaveTick(); return;
                case Rush: RushTick(); return;
                case Rain:
                case Horde: Fill(HordeSize.Value); return;
                case Sizes: SizeTick(); return;
            }
            if (running == Flags)                        // it keeps its own time
            {
                if (!Ctf.Here) Stop("The flag arena was closed");
                else if (!Ctf.Enough()) Stop("A whole team has left");
                else if (Ctf.Guns.Value) Paintball.HostTick();
                return;
            }
            if (Time.time > ends) { Reward(Leader()); Stop("Time's up"); return; }
            if (running == Fight || running == Teams) return;
            var at = Places();
            if (running == Tag) TagTick(at);
            else if (running == Hide) HideTick(at);
            else if (running == Ball) BallTick(at);
            else if (running == Guns)
            {
                if (!Gym.Here || Gym.Kind != "paint") Stop("The paintball map was closed");
                else if (!Paintball.HostTick()) Stop("A whole team has left");
            }
        }

        // ---- titan games ----

        private static void RushTick()
        {
            if (Spawner.BossCount > 0) return;
            if (left == 1) { left = 0; next = Time.time + 8f; Link.Announce($"Boss {wave} is gone! Next one coming"); return; }
            int kind = wave % 3;
            string why = Spawner.Boss(kind);
            if (why != null) { Plugin.Say(why, true); Stop("Boss rush stopped"); return; }
            wave++;
            left = 1;
            Link.Announce($"Boss {wave}: {Spawner.BossNames[kind]} Titan");
        }

        private static void WaveTick()
        {
            mine.RemoveAll(Spawner.Gone);
            left = mine.Count;
            if (wave > 0 && (left > 0 || Spawner.BossCount > 0) && Time.time < waveEnds) return;
            if (wave > 0 && waveEnds > 0f)
            {
                Link.Announce(left > 0 ? $"Wave {wave} ran out of time" : $"Wave {wave} cleared!");
                waveEnds = 0f;
                next = Time.time + 8f;
                return;
            }
            wave++;
            waveEnds = Time.time + 360f;
            int count = Mathf.Min(4 + wave * 2, 40);
            float grow = Mathf.Min(1.5f + wave * 0.15f, 5f);
            for (int i = 0; i < count; i++)
            {
                float r = Random.value;
                string kind = r < 0.1f + wave * 0.02f ? "Abnormal" : r > 0.88f ? "Crawler" : "Normal";
                var g = Spawner.Make(kind, kind == "Crawler" ? 0f : Random.Range(grow, grow + 1.5f));
                if (g != null) mine.Add(g);
            }
            left = mine.Count;
            bool boss = wave % WaveBoss.Value == 0 && Spawner.Boss(Random.Range(0, 3)) == null;
            Link.Announce(boss ? $"Wave {wave}: {left} titans and a boss" : $"Wave {wave}: {left} titans");
        }

        private static void Fill(int max)
        {
            if (Time.time < nextSpawn || Plugin.Alive().Count >= max) return;
            nextSpawn = Time.time + 0.4f;
            float r = Random.value;
            Spawner.Make(r < 0.2f ? "Abnormal" : r > 0.9f && running != Rain ? "Crawler" : "Normal");
        }

        private static void SizeTick()
        {
            if (Time.time > waveEnds)
            {
                waveEnds = Time.time + 90f;
                size = (size + Random.Range(1, SizeValues.Length)) % SizeValues.Length;      // never the same twice in a row
                sized.Clear();
                Link.Announce(SizeNames[size] + " titans!");
            }
            ResizeAll(SizeValues[size]);
        }

        private static void ResizeAll(float value)
        {
            foreach (var t in Plugin.Alive())
            {
                int id = t.GetInstanceID();
                if (!seen.TryGetValue(id, out float since)) { seen[id] = Time.time; continue; }
                if (Time.time - since > 2f && sized.Add(id)) Spawner.SetSize(t.gameObject, value);
            }
        }

        // ---- random events ----

        private static void EventTick()
        {
            if (eventName != null)
            {
                if (eventHorde) Fill(HordeSize.Value);
                if (eventGiants) ResizeAll(7f);
                if (Time.time > eventEnds) { string was = eventName; EndEvent(); Link.Announce(was + " is over"); }
                return;
            }
            if (!Events.Value) { nextEvent = 0f; return; }
            if (nextEvent == 0f) nextEvent = Time.time + 240f;
            if (Time.time > nextEvent) Event();
        }

        internal static void Event()
        {
            if (!Host) { Plugin.Say("Only the host of a server can do that", true); return; }
            EndEvent();
            nextEvent = Time.time + 240f;
            eventEnds = Time.time + 60f;
            switch (Random.Range(0, 5))
            {
                case 0: eventName = "Crawler minute"; Spawner.Only = "Crawler"; break;
                case 1: eventName = "Abnormal minute"; Spawner.Only = "Abnormal"; break;
                case 2: eventName = "Surprise boss"; Spawner.Boss(Random.Range(0, 3)); break;
                case 3: eventName = "Giant minute"; eventGiants = true; sized.Clear(); break;
                default: eventName = "Titan rush"; eventHorde = true; break;
            }
            Link.Announce(eventName + "!");
        }

        private static void EndEvent() { eventName = null; eventHorde = eventGiants = false; Spawner.Only = null; }

        // ---- who and where ----

        private static List<PunPlayer> Players(bool all)
        {
            var l = new List<PunPlayer>();
            foreach (var p in PhotonNetwork.PlayerList) if (all || Link.Playing(p)) l.Add(p);
            return l;
        }

        internal static string Ready()
        {
            if (!PhotonNetwork.InRoom) return "nobody";
            var l = new List<string>();
            foreach (var p in Players(false)) l.Add(Plugin.Clean(p.NickName));
            return l.Count == 0 ? "nobody" : string.Join(", ", l.ToArray());
        }

        internal static string Name(int actor)
        {
            var p = PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.GetPlayer(actor) : null;
            return p != null ? Plugin.Clean(p.NickName) : "?";
        }

        internal static Dictionary<int, Vector3> Places()
        {
            var d = new Dictionary<int, Vector3>();
            var pm = PlayerManager.instance;
            foreach (var na in People())
            {
                if (na == null || na.photonView == null) continue;
                if (na.photonView.IsMine) { if (pm != null && pm.centerEyeAnchor != null) d[na.photonView.OwnerActorNr] = pm.centerEyeAnchor.transform.position; }
                else if (Link.Head(na, out var p)) d[na.photonView.OwnerActorNr] = p;
            }
            return d;
        }

        private static NetworkAssign[] people = new NetworkAssign[0];
        private static float nextPeople;

        /// <summary>Everyone's avatar. Looked up once a second, because that is slow.</summary>
        internal static NetworkAssign[] People()
        {
            if (Time.unscaledTime > nextPeople) { nextPeople = Time.unscaledTime + 1f; people = UnityEngine.Object.FindObjectsOfType<NetworkAssign>(); }
            return people;
        }

        internal static bool HeadOf(int actor, out Vector3 head)
        {
            head = Vector3.zero;
            foreach (var na in People()) if (na != null && na.photonView != null && na.photonView.OwnerActorNr == actor && Link.Head(na, out head)) return true;
            return false;
        }

        private static void Add(int actor, int n) { score.TryGetValue(actor, out int s); score[actor] = s + n; }

        /// <summary>Blade fights: a loser said who beat them.</summary>
        internal static void Down(int winner) { if (running == Fight || running == Teams) Add(winner, 1); }

        private static string Scores()
        {
            if (running == Flags) return Ctf.Status();
            if (running == Ball || running == Guns) return $"Red {caps[0]} - Blue {caps[1]}";
            if (running == Hide) return seekers.Count == 1 ? "1 seeker" : seekers.Count + " seekers";
            if (running == Teams)
            {
                int r = 0, b = 0;
                foreach (var kv in score) if (team.TryGetValue(kv.Key, out int t)) { if (t == 0) r += kv.Value; else b += kv.Value; }
                return $"Red {r} - Blue {b}";
            }
            var l = new List<KeyValuePair<int, int>>(score);
            l.Sort((x, y) => y.Value.CompareTo(x.Value));
            var sb = new StringBuilder();
            for (int i = 0; i < l.Count && i < 3; i++) sb.Append(i > 0 ? ", " : "").Append(Name(l[i].Key)).Append(' ').Append(l[i].Value);
            return sb.ToString();
        }

        // ---- player games ----

        private static void TagTick(Dictionary<int, Vector3> at)
        {
            var l = Players(Everyone.Value);
            if (l.Count < 2) { Stop("Not enough players"); return; }
            if (!l.Exists(p => p.ActorNumber == it)) { it = l[0].ActorNumber; Link.Announce($"{Name(it)} is it"); }
            foreach (var p in l) if (p.ActorNumber != it) Add(p.ActorNumber, 1);
            if (Time.time < safeUntil || !at.TryGetValue(it, out var me)) return;
            foreach (var p in l)
            {
                if (p.ActorNumber == it || !at.TryGetValue(p.ActorNumber, out var o) || Vector3.Distance(me, o) > Touch) continue;
                string old = Name(it);
                it = p.ActorNumber;
                safeUntil = Time.time + 4f;
                Link.Announce($"{old} tagged {Name(it)}!");
                return;
            }
        }

        private static void HideTick(Dictionary<int, Vector3> at)
        {
            if (seekAt > 0f)
            {
                if (Time.time < seekAt) return;
                seekAt = 0f;
                Link.Announce("Seekers go!");
            }
            seekers.RemoveWhere(a => PhotonNetwork.CurrentRoom.GetPlayer(a) == null);
            if (seekers.Count == 0) { Stop("The seeker left"); return; }
            int hiding = 0;
            foreach (var p in Players(Everyone.Value))
            {
                if (seekers.Contains(p.ActorNumber)) continue;
                bool found = false;
                if (at.TryGetValue(p.ActorNumber, out var o))
                    foreach (var s in seekers) if (at.TryGetValue(s, out var sp) && Vector3.Distance(sp, o) <= Touch) { found = true; break; }
                if (!found) { hiding++; continue; }
                seekers.Add(p.ActorNumber);
                Link.Announce($"{Name(p.ActorNumber)} was found and now seeks");
            }
            if (hiding == 0) Stop("Everyone was found. Seekers win");
        }

        /// <summary>The team that is ahead: 0 red, 1 blue, -1 nobody or not a team game.</summary>
        private static int Leader()
        {
            int r = caps[0], b = caps[1];
            if (running == Teams) foreach (var kv in score) if (team.TryGetValue(kv.Key, out int t)) { if (t == 0) r += kv.Value; else b += kv.Value; }
            return r == b ? -1 : r > b ? 0 : 1;
        }

        /// <summary>Coins and XP for everyone on the team that won. Each player's own DoggoLeveling adds them. Call it before Stop.</summary>
        private static void Reward(int side)
        {
            if (side < 0) return;
            foreach (var kv in team)
            {
                if (kv.Value != side) continue;
                if (kv.Key == PhotonNetwork.LocalPlayer.ActorNumber) Progress.WonGame();
                else if (PhotonNetwork.CurrentRoom.GetPlayer(kv.Key) != null) Link.SendOwnTo(kv.Key, "gamewon");
            }
        }

        /// <summary>Their DoggoLeveling knows the gym and its games.</summary>
        private static bool HasGym(PunPlayer p, int minor) => p.IsLocal || p.CustomProperties != null && p.CustomProperties.ContainsKey(Link.Mine)
            && System.Version.TryParse(p.CustomProperties[Link.Mine] as string ?? "", out var v) && v >= new System.Version(1, minor);

        /// <summary>Paintball: a hit for this team.</summary>
        internal static void PaintPoint(int side, string text)
        {
            if (running != Guns) return;
            caps[side]++;
            Gym.Score(caps[0], caps[1]);
            Link.Announce($"{text} Red {caps[0]} - Blue {caps[1]}");
            if (caps[side] < Paintball.Points.Value) return;
            Reward(side);
            Stop((side == 0 ? "Red" : "Blue") + " wins");
        }

        private static void BallTick(Dictionary<int, Vector3> at)
        {
            if (!Gym.Here || Gym.Kind != "gym") { Stop("The gym was closed"); return; }
            if (nextRound > 0f)
            {
                if (Time.time < nextRound) return;
                nextRound = 0f;
                Dodge.Round();
                Link.Announce("Next round!");
                return;
            }
            int won = Dodge.Winner(at);
            if (won < 0) return;
            foreach (int a in new List<int>(team.Keys)) if (PhotonNetwork.CurrentRoom.GetPlayer(a) == null) team.Remove(a);
            bool red = false, blue = false;
            foreach (var kv in team) if (kv.Value == 0) red = true; else blue = true;
            caps[won]++;
            Gym.Score(caps[0], caps[1]);
            string name = won == 0 ? "Red" : "Blue";
            if (caps[won] >= DodgeRounds.Value) { Reward(won); Stop(name + " wins"); return; }
            if (!red || !blue) { Stop("A whole team has left"); return; }
            Link.Announce($"{name} wins the round! Red {caps[0]} - Blue {caps[1]}");
            nextRound = Time.time + 5f;
        }

        /// <summary>Capture the flag is over. Side -1 = nobody won.</summary>
        internal static void FlagsOver(int side, string text)
        {
            if (running != Flags) return;
            caps[0] = caps[1] = 0;
            Reward(side);
            flagsText = text;
            Stop(text);
        }

        private static string flagsText;
    }
}
