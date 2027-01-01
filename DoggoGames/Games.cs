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
            Tag = "Tag", Hide = "Hide and seek", Flags = "Capture the flag", Fight = "Blade fight", Teams = "Team blade fight", Ball = "Dodgeball", Guns = "Paintball",
            Crawl = "Dungeon", Hill = "King of the hill", Potato = "Hot potato", Race = "Kill race", Lava = "Floor is lava",
            Undead = "Zombies", Castle = "Protect the castle", Royal = "Battle royale", Gunner = "Gun game", Props = "Prop hunt", Football = "Football", Volley = "Volleyball", Bowl = "Bowling", Park = "Parkour race", Town = "Fight for Shiganshina";
        internal const string KillsKey = "dgKills", LavaKey = "dgLava";
        internal static readonly string[] Names = { Waves, Rush, Rain, Horde, Sizes, Tag, Hide, Flags, Fight, Teams, Ball, Guns, Crawl, Hill, Potato, Race, Lava, Undead, Castle, Royal, Gunner, Props, Football, Volley, Bowl, Park, Town };
        /// <summary>The first of the games of 1.33.</summary>
        internal static readonly int NewOnes = Array.IndexOf(Names, Undead);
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
            "On the paintball map, with paint guns. A hit sends you back to your base and gives the other team a point.",
            "Everyone together against goblins and skeletons, on foot with your blades. Every round is a new room, and every third room has a mini boss.",
            "In the colosseum, with blades. Stand alone on the hill in the middle to score.",
            "One player holds the bomb and passes it on by touching someone. Whoever holds it when it goes off is out. The last one wins.",
            "Kill titans. The first player with enough kills wins.",
            "After 10 seconds the floor is lava: touch it and you are out. The last one in the air wins.",
            "Together against waves of zombies on a graveyard. Hits and kills give points: open doors with them, and buy bombs, potions and strength.",
            "Together: protect the crystal of the castle for 12 waves. Alone works too.",
            "Blades, on the normal map. The circle gets smaller, and outside it you lose health. Who is down is out. The last one wins.",
            "On the paintball map, everyone for themselves. Every second hit gives you the next gun. The first with 10 hits wins.",
            "In a village of its own, with houses, a barn, a tower and a maze. Most of you look like crates, barrels, bushes and stones and hide. The others wait 40 seconds, and then they seek with paint guns. Who is found seeks too.",
            "In the sports hall, two teams. Run into the ball or hit it with your hands. 5 goals win.",
            "In the sports hall, two teams. Hit the ball over the net with your hands. 11 points win.",
            "In the sports hall. One after the other, five rounds with two balls each.",
            "Everyone on the same course. The first at the end wins.",
            "Together, only on Shiganshina. The Colossal Titan breaks the gate and the Armoured Titan runs in. Break his armour with thunder spears, cut behind his knees, then his nape, before the town has fallen. Everyone gets thunder spears."
        };
        private static readonly string[] SizeNames = { "Tiny", "Small", "Normal", "Big", "Giant" };
        private static readonly float[] SizeValues = { 0.5f, 1f, 2.2f, 5f, 9f };
        private const float Touch = 2.5f;

        internal static ConfigEntry<int> HordeSize, WaveBoss, Minutes, FightHealth, DodgeLives, DodgeRounds, HillPoints, KillGoal, ParkCourse;
        internal static ConfigEntry<bool> Events, Everyone, PaintFort;
        private static readonly List<int> alive = new List<int>();          // hot potato and lava: who is still in
        private static float fuse, grounded, nextRules;
        private static int killGoal;
        private static bool lava, lavaWas, lavaOut, lavaLeft; private static float lavaFrom;
        internal static int Pick;
        private static string running, eventName;
        private static int wave, left, size = 2;
        private static float next, waveEnds, nextEvent, eventEnds, nextSpawn;
        private static bool eventHorde, eventGiants;
        private static readonly List<GameObject> mine = new List<GameObject>();
        private static readonly Dictionary<int, float> seen = new Dictionary<int, float>();
        private static readonly HashSet<int> sized = new HashSet<int>();

        private static float ends, seekAt, safeUntil;
        private static int it = -1, firstSeeker;
        private static readonly HashSet<int> seekers = new HashSet<int>();
        private static readonly Dictionary<int, int> team = new Dictionary<int, int>(), score = new Dictionary<int, int>();
        private static readonly int[] caps = new int[2];

        internal static bool Host => PhotonNetwork.InRoom && PhotonNetwork.IsMasterClient;
        /// <summary>Why you can't: you are in no server, or you are not its host.</summary>
        internal static string Not(string what) => (PhotonNetwork.InRoom ? "Only the host can " : "You are in no server. Host one first, then you can ") + what;
        /// <summary>The game's own spawner waits.</summary>
        internal static bool OwnSpawns => running == Waves || running == Rush || running == Town;
        internal static bool Running => running != null || eventName != null;
        internal static bool FromSky => running == Rain;
        private static bool PlayerGame => running != null && Array.IndexOf(Names, running) >= 5;
        private static bool GymGame(string game) => game == Flags || game == Ball || game == Guns || game == Crawl || game == Hill || Fights(game) || SportOf(game) > 0 || game == Gunner || game == Props || game == Park;
        /// <summary>Dungeon.cs runs it.</summary>
        private static bool Fights(string game) => game == Crawl || game == Undead || game == Castle;
        private static int SportOf(string game) => game == Football ? NewGames.Football : game == Volley ? NewGames.Volley : game == Bowl ? NewGames.Bowling : 0;
        private static bool AloneToo(string game) => Fights(game) || SportOf(game) > 0 || game == Park;
        private static bool Ready(string game) => Gym.Here && Gym.Kind == Map(game) && (SportOf(game) == 0 || Gym.BuiltRoom == SportOf(game));
        private static string Map(string game) => game == Undead ? "zombies" : game == Castle ? "castle" : SportOf(game) > 0 ? "hall" : game == Park ? "parkour" : game == Props ? "village" : game == Gunner ? "paint" : game == Guns ? PaintFort.Value ? "fort" : "paint" : game == Flags ? "flags" : game == Crawl ? "dungeon" : game == Hill ? "colosseum" : "gym";
        /// <summary>Everyone for themselves.</summary>
        private static bool Solo(string game) => game == Royal || game == Gunner || game == Bowl || game == Park || game == Hill || game == Potato || game == Race || game == Lava || game == Tag || game == Fight;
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
            HillPoints = c.Bind("Games", "HillPoints", 40, new ConfigDescription("King of the hill: points to win. You get two each second you stand alone on the hill.", new AcceptableValueRange<int>(10, 200)));
            KillGoal = c.Bind("Games", "KillRaceGoal", 10, new ConfigDescription("Kill race: titan kills to win.", new AcceptableValueRange<int>(3, 100)));
            ParkCourse = c.Bind("Games", "ParkourCourse", 0, new ConfigDescription("Parkour race: 1 easy, 2 medium, 3 hard, 0 = one after the other.", new AcceptableValueRange<int>(0, 3)));
            PaintFort = c.Bind("Games", "PaintballOnTheFort", false, "Paintball games are played on the fort instead of the field.");
            Events = c.Bind("Games", "RandomEvents", false, "A random event every 4 minutes: all crawlers, all abnormals, a surprise boss, giants or a rush of titans.");
        }

        internal static void Clear()                     // a new level
        {
            Shigan.Forget();
            running = waiting = null;
            Dodge.Clear();
            Paintball.Clear();
            Ctf.Clear();
            NewGames.Forget();
            Reset();
        }

        private static void Reset()
        {
            wave = left = toMake = 0;
            size = 2;
            next = waveEnds = nextEvent = nextSpawn = 0f;
            mine.Clear(); sized.Clear(); seen.Clear();
            seekers.Clear(); team.Clear(); score.Clear(); alive.Clear();
            fuse = 0f;
            caps[0] = caps[1] = 0;
            EndEvent();
        }

        internal static string Describe() => About[Pick];
        internal static string AboutOf(int i) => About[i];

        internal static string Status()
        {
            if (!PhotonNetwork.InRoom) return "You are not in a server";
            if (!Host) return "Only the host can start a game";
            string s = waiting != null ? "Opening the map..." : running == null ? "No game running" : running == Waves ? $"Wave {wave}, {left} titans left" : running == Horde ? $"The horde, wave {wave}" : running == Rush ? $"Boss {wave}"
                : running == Town ? Shigan.Status() : running == Sizes ? SizeNames[size] + " titans" : PlayerGame ? running == Flags || Fights(running) || running == Race || running == Bowl || running == Park ? $"{running}. {Scores()}" : $"{running}, {Mathf.Max(0f, ends - Time.time):0} s left. {Scores()}" : running;
            return eventName != null ? s + ". Event: " + eventName : s;
        }

        // ---- start and stop ----

        internal static void Start()
        {
            if (!Host) { Plugin.Say(Not("start games"), true); return; }
            string pick = Names[Pick];
            if (pick == Town) { Shiganshina(); return; }
            if (Fights(pick) && !Parts.Here(Parts.Dungeon)) { Parts.Need(Parts.Dungeon); return; }
            List<PunPlayer> l = null;
            if (Pick >= 5)
            {
                l = Players(Everyone.Value && (pick == Tag || pick == Hide));
                l.RemoveAll(p => !Parts.Has(p, Parts.Games) || Fights(pick) && !Parts.Has(p, Parts.Dungeon));
                if (l.Count < (AloneToo(pick) ? 1 : 2))      // you can go into the dungeon alone
                {
                    Plugin.Say(Link.ExtrasHere && !Link.Playing(PhotonNetwork.LocalPlayer) ? "Switch on Join Party Games in Doggo Extras first" : "Needs at least 2 players who have the mod", true);
                    return;
                }
                if (pick == Potato || pick == Race || pick == Lava || pick == Royal)
                {
                    int from = pick == Royal ? 33 : 27;
                    l.RemoveAll(p => !HasGym(p, from));
                    if (l.Count < 2) { Plugin.Say($"Needs at least 2 players with DoggoLeveling 1.{from}.0 or newer", true); return; }
                }
                if (GymGame(pick))
                {
                    int needs = pick == Props ? 64 : Array.IndexOf(Names, pick) >= NewOnes ? 33 : pick == Crawl ? 31 : pick == Hill || pick == Guns && PaintFort.Value ? 27 : pick == Flags ? 26 : pick == Guns ? 21 : 19;
                    l.RemoveAll(p => !HasGym(p, needs));
                    if (l.Count < (AloneToo(pick) ? 1 : 2)) { Plugin.Say($"Needs at least 2 players with DoggoLeveling 1.{needs}.0 or newer", true); return; }
                    if (!Ready(pick))
                    {
                        if (SportOf(pick) > 0) Gym.PutRoom(SportOf(pick));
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
                seekers.Add(firstSeeker = l[0].ActorNumber);
                seekAt = Time.time + 30f;
                Link.Announce($"Hide! {Name(l[0].ActorNumber)} seeks in 30 seconds");
            }
            else if (running == Royal)
            {
                foreach (var p in l) alive.Add(p.ActorNumber);
                Vector3 mid = Vector3.zero;
                int n = 0;
                foreach (var at in Places().Values) if (!Gym.Contains(at)) { mid += at; n++; }
                if (n > 0) mid /= n;
                ends = Time.time + 600f;
                NewGames.RoyaleBegin(mid, 150f, 210f);
                Link.Announce("Battle royale! Stay in the circle. It gets smaller in 15 seconds. Who is down is out");
            }
            else if (running == Gunner || running == Props || running == Bowl || running == Park)
            {
                int seek = l.Count < 4 ? 1 : l.Count / 3;
                for (int i = 0; i < l.Count; i++) team[l[i].ActorNumber] = running == Props ? i >= seek ? 1 : 0 : i % 2;
                if (running != Park) { Gym.Score(0, 0); Gym.Spots(team); }
                if (running == Gunner) { Paintball.Begin(team, Paintball.GunStyle); Link.Announce("Gun game! Every second hit gives you the next gun. The first with 10 hits wins"); }
                if (running == Props) { Paintball.Begin(team, Paintball.PropStyle, 40f); Link.Announce("Prop hunt! Hide in 40 seconds. Left trigger = look like something else"); }
                if (running == Bowl) { ends = Time.time + 3600f; NewGames.SportBegin(NewGames.Bowling, team); Link.Announce($"Bowling! Five rounds. {Name(l[0].ActorNumber)} starts"); }
                if (running == Park) { lastCourse = lastCourse % 3 + 1; NewGames.ParkBegin(ParkCourse.Value > 0 ? ParkCourse.Value : lastCourse); Link.Announce("Parkour race! The first at the end wins"); }
            }
            else if (Fights(running) || running == Hill)
            {
                for (int i = 0; i < l.Count; i++) team[l[i].ActorNumber] = running == Hill ? i % 2 : 0;
                Gym.Score(0, 0);
                Gym.Spots(team);
                if (Fights(running)) Dungeon.Begin(l.Count);
                else Link.Announce($"King of the hill! Stand alone on the hill in the middle. {HillPoints.Value} points win");
            }
            else if (running == Potato || running == Lava)
            {
                foreach (var p in l) alive.Add(p.ActorNumber);
                if (running == Potato)
                {
                    it = l[0].ActorNumber;
                    fuse = Time.time + Random.Range(18f, 28f);
                    safeUntil = Time.time + 3f;
                    Link.Announce($"Hot potato! {Name(it)} holds the bomb. Touch someone to pass it on");
                }
                else { fuse = Time.time + 10f; Link.Announce("In 10 seconds the floor is lava! Get in the air and stay there"); }
            }
            else if (running == Race) Link.Announce($"Kill race! The first with {KillGoal.Value} titan kills wins");
            else
            {
                var names = new[] { new List<string>(), new List<string>() };
                var side = Sides(l);
                for (int i = 0; i < l.Count; i++) { team[l[i].ActorNumber] = side[i]; names[side[i]].Add(Plugin.Clean(l[i].NickName)); }
                if (UsesGym) { Gym.Score(0, 0); safeUntil = Time.time + 6f; }
                if (running == Flags || running == Guns) Gym.Spots(team);
                if (running == Guns || running == Flags && Ctf.Guns.Value) Paintball.Begin(team);
                if (running == Flags) Ctf.Begin(team, Minutes.Value);
                if (running == Ball) Dodge.Begin(team);
                if (SportOf(running) > 0)
                {
                    Gym.Spots(team);
                    NewGames.SportBegin(SportOf(running), team);
                    if (l.Count == 1) { Link.Announce("Practice: you play alone"); Publish(); return; }
                }
                nextRound = 0f;
                Link.Announce(running == Fight ? "Blade fight! Everyone for themselves"
                    : $"Red: {string.Join(", ", names[0].ToArray())} | Blue: {string.Join(", ", names[1].ToArray())}");
            }
            Publish();
        }

        private static void Shiganshina()
        {
            string no = Shigan.Why();
            if (no != null) { Plugin.Say(no, true); return; }
            if (Link.ExtrasHere && !Link.Playing(PhotonNetwork.LocalPlayer)) { Plugin.Say("Switch on Join Party Games in Doggo Extras first", true); return; }
            waiting = null;
            if (running != null) Stop(null);
            Reset();
            running = Town;
            Spawner.DismissBosses();
            Shigan.Begin();
            Publish();
        }
        /// <summary>Host: the Armoured Titan is beaten, and everybody with the mod gets what a won game pays.</summary>
        internal static void ShiganWon() { foreach (var p in Players(false)) RewardOne(p.ActorNumber); }

        internal static void Stop(string why)
        {
            if (running == null && eventName == null) return;
            bool players = PlayerGame;
            string s = players && !(running == Flags && why == flagsText) ? Scores() : "";
            running = null;
            Shigan.End();
            if (Host) { Dodge.End(); Paintball.End(); Ctf.End(); Dungeon.End(); NewGames.SportEnd(); NewGames.RoyaleEnd(); }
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
                { { Link.FightKey, running == Fight || running == Teams || running == Hill || running == Royal ? FightHealth.Value : 0 }, { Link.TeamKey, sb.ToString() }, { KillsKey, running == Race ? KillGoal.Value : 0 }, { LavaKey, 0 } });
        }

        // ---- upkeep, twice a second ----

        // When the host leaves, everything he had going is over and closed, and the next one starts with a fresh map.
        private static int lastHost;
        private static string lastRoom = "";

        /// <summary>I am the host now. What the others see ends with these words of mine.</summary>
        private static void TakeOver()
        {
            if (running != null || eventName != null) return;
            bool boss = Frost.Here || Frost.Rushing, place = Gym.Asked, game = Link.Room(FairPlay.GameKey) is bool g && g || Link.Room(Link.FightKey) is int f && f > 0 || Link.Room(KillsKey) is int k && k > 0 || Link.Room(LavaKey) is int l && l > 0;
            Shigan.End();
            if (!Link.ExtrasHere) { Dodge.End(); Paintball.End(); Ctf.End(); Dungeon.Left(); NewGames.SportEnd(); NewGames.RoyaleEnd(); if (game) Publish(); }
            Frost.Dismiss();
            if (place) Gym.Close();
            if (boss || game || place) Link.Announce("The host has left. What was going on is over, and the map is fresh for the new host");
        }

        /// <summary>Somebody without the mod is the host now, so nobody can end it with a word. The first of us takes the place down, and everyone's own game ends the rest by itself.</summary>
        private static void NobodyLeads()
        {
            foreach (var p in PhotonNetwork.PlayerListOthers) if (Link.Playing(p) && p.ActorNumber < PhotonNetwork.LocalPlayer.ActorNumber) return;
            PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable { { Gym.PlaceKey, null }, { Gym.KindKey, null }, { FairPlay.GameKey, null }, { NowKey, null }, { SidesKey, null }, { Link.FightKey, null }, { KillsKey, null }, { LavaKey, null } });
        }

        /// <summary>Every half second: is it still the same host?</summary>
        private static void HostLook()
        {
            var room = PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom : null;
            var host = room != null ? PhotonNetwork.MasterClient : null;
            string name = room != null ? room.Name ?? "" : "";
            bool left = host != null && lastHost > 0 && host.ActorNumber != lastHost && name == lastRoom;
            if (host != null || room == null) { lastHost = host != null ? host.ActorNumber : 0; lastRoom = name; }
            if (!left) return;
            Races.HostLeft();
            if (!Host) Shigan.Left();
            if (Host) TakeOver(); else if (!Link.Playing(host)) NobodyLeads();
        }

        internal static void SlowTick()
        {
            HostLook();
            if (PhotonNetwork.InRoom) Link.Publish(TeamPick, MyPick);
            if (Host) TellOn(); else if (PhotonNetwork.InRoom) HearOn(); else toldNow = "";
            Clock();
            if (!Host)
            {
                waiting = null;
                if (running != null || eventName != null) { running = null; Reset(); }
                return;
            }
            if (waiting != null)
            {
                if (Ready(waiting)) { Pick = Array.IndexOf(Names, waiting); waiting = null; Start(); }
                else if (Time.time > waitEnds) { waiting = null; Plugin.Say("The map could not be opened", true); }
            }
            EventTick();
            if (running == null || Time.time < next) return;
            switch (running)
            {
                case Waves: WaveTick(); return;
                case Rush: RushTick(); return;
                case Rain: Fill(HordeSize.Value); return;
                case Horde: HordeTick(); return;
                case Sizes: SizeTick(); return;
            }
            if (running == Flags)                        // it keeps its own time
            {
                if (!Ctf.Here) Stop("The flag arena was closed");
                else if (!Ctf.Enough()) Stop("A whole team has left");
                else if (Ctf.Guns.Value) Paintball.HostTick();
                return;
            }
            if (Fights(running) || running == Race || running == Town) return;        // no clock: the dungeon goes on every frame, the race until someone has enough
            if (Time.time > ends && running == Props)
            {
                foreach (var kv in team) if (Paintball.IsProp(kv.Key)) RewardOne(kv.Key);
                Stop("Time's up. The things win");
                return;
            }
            if (Time.time > ends && running == Hide)
            {
                foreach (var p in Players(Everyone.Value)) if (!seekers.Contains(p.ActorNumber)) RewardOne(p.ActorNumber);
                Stop("Time's up. Who was not found wins");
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
                if (!Gym.Here || !Gym.Paints) Stop("The paintball map was closed");
                else if (!Paintball.HostTick()) Stop("A whole team has left");
            }
            else if (running == Hill) HillTick(at);
            else if (running == Potato) PotatoTick(at);
            else if (running == Lava) LavaTick();
            else if (running == Royal)
            {
                alive.RemoveAll(a => PhotonNetwork.CurrentRoom.GetPlayer(a) == null);
                if (alive.Count < 2) LastOne();
            }
            else if (running == Gunner)
            {
                if (!Gym.Here || Gym.Kind != "paint") Stop("The paintball map was closed");
                else if (!Paintball.HostTick()) Stop("Not enough players");
            }
            else if (running == Props)
            {
                if (!Gym.Here || Gym.Kind != "village") Stop("The village was closed");
                else if (!Paintball.HostTick()) Stop(Paintball.Hiding > 0 ? "The seekers have left" : "Everyone who was hiding has left");
            }
            else if (SportOf(running) > 0)
            {
                if (!Ready(running)) Stop("The sports hall was closed");
                else if (!NewGames.SportEnough()) Stop("A whole team has left");
            }
            else if (running == Park && (!Gym.Here || Gym.Kind != "parkour")) Stop("The parkour was closed");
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
            if (wave > 0 && Time.time < waveEnds) More();
            left = mine.Count + toMake;
            if (wave > 0 && (left > 0 || Spawner.BossCount > 0) && Time.time < waveEnds) return;
            if (wave > 0 && waveEnds > 0f)
            {
                Link.Announce(left > 0 ? $"Wave {wave} ran out of time" : $"Wave {wave} cleared!");
                waveEnds = 0f;
                toMake = 0;
                next = Time.time + 8f;
                return;
            }
            wave++;
            int crowd = PhotonNetwork.CurrentRoom.PlayerCount;
            toMake = DoggoLeveling.Waves.Titans(wave, crowd);
            waveEnds = Time.time + DoggoLeveling.Waves.Time(toMake);
            More();
            int bosses = 0;
            if (wave % WaveBoss.Value == 0) for (int k = Random.Range(0, 3), i = 0; i < DoggoLeveling.Waves.Bosses(wave); i++, k = (k + 1) % 3) if (Spawner.Boss(k) == null) bosses++;
            string news = DoggoLeveling.Waves.TitanNews(wave);
            Link.Announce($"Wave {wave}{(news.Length > 0 ? ", " + news : "")}: {left} titans{(bosses > 1 ? " and two bosses" : bosses > 0 ? " and a boss" : "")}");
        }

        private static int toMake;                       // titans of this wave that wait until there is room for them
        /// <summary>The titans of a wave don't come all at once: never more than the headsets can take.</summary>
        private static void More()
        {
            int most = DoggoLeveling.Waves.TitansAtOnce(wave, PhotonNetwork.CurrentRoom.PlayerCount);
            for (int n = 0; toMake > 0 && mine.Count < most && n < 6; n++)
            {
                float r = Random.value;
                string kind = r < DoggoLeveling.Waves.Abnormal(wave) ? "Abnormal" : r > 0.9f ? "Crawler" : "Normal";
                float big = DoggoLeveling.Waves.Size(wave);
                var g = Spawner.Make(kind, kind == "Crawler" ? 0f : Random.Range(big, big + 1.5f));
                toMake--;
                if (g == null) continue;
                mine.Add(g);
                Spawner.Quicker(g, DoggoLeveling.Waves.Speed(wave));
            }
            left = mine.Count + toMake;
        }

        /// <summary>The horde never ends, and every 75 seconds a harder wave of it begins.</summary>
        private static void HordeTick()
        {
            int crowd = PhotonNetwork.CurrentRoom.PlayerCount;
            if (Time.time > waveEnds)
            {
                wave++;
                waveEnds = Time.time + DoggoLeveling.Waves.HordeStep;
                string news = DoggoLeveling.Waves.TitanNews(wave);
                Link.Announce(news.Length > 0 ? $"The horde, wave {wave}: {news}!" : "The horde is coming!");
            }
            if (Time.time < nextSpawn || Plugin.Alive().Count >= DoggoLeveling.Waves.HordeAtOnce(wave, crowd, HordeSize.Value)) return;
            nextSpawn = Time.time + 0.4f;
            float r = Random.value, big = DoggoLeveling.Waves.Size(wave);
            string kind = r < DoggoLeveling.Waves.Abnormal(wave + 2) ? "Abnormal" : r > 0.92f ? "Crawler" : "Normal";
            Spawner.Quicker(Spawner.Make(kind, kind == "Crawler" ? 0f : Random.Range(big, big + 1.5f)), DoggoLeveling.Waves.Speed(wave));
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
            if (!Host) { Plugin.Say(Not("do that"), true); return; }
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

        // ---- who is in which team, and joining a game that is on ----

        internal const string NowKey = "dgNow", SidesKey = "dgSides", TeamPick = "dgTeam";
        private static readonly string[] sided = { Teams, Flags, Ball, Guns, Football, Volley };
        /// <summary>My team for the next game: 0 red, 1 blue, -1 = the host's choice.</summary>
        internal static int MyPick { get; private set; } = -1;
        private static string toldNow = "";
        private static float tellNow;

        /// <summary>The game that is on in this server, for everybody. Null = none.</summary>
        internal static string On { get { string s = !PhotonNetwork.InRoom ? null : Host ? running ?? (eventName != null ? "Random event" : null) : Link.Room(NowKey) as string; return string.IsNullOrEmpty(s) ? null : s; } }
        internal static bool Sided => On != null && Array.IndexOf(sided, On) >= 0;
        /// <summary>A game with the game's own titans, so they stay to be seen, also next to a boss.</summary>
        internal static bool TitansWanted { get { string s = On; return s == Waves || s == Rain || s == Horde || s == Sizes || s == Race || s == "Random event"; } }

        private static Dictionary<int, int> SidesNow()
        {
            var d = new Dictionary<int, int>();
            if (Host) { if (running != null) foreach (var kv in team) d[kv.Key] = kv.Value; return d; }
            if (Link.Room(SidesKey) is string s)
                foreach (var part in s.Split(',')) { int k = part.IndexOf(':'); if (k > 0 && int.TryParse(part.Substring(0, k), out int a) && int.TryParse(part.Substring(k + 1), out int t)) d[a] = t; }
            return d;
        }

        private static void TellOn()                     // host, twice a second
        {
            string now = On ?? "";
            var sb = new StringBuilder();
            if (now.Length > 0) foreach (var kv in SidesNow()) if (sb.Length < 380) sb.Append(kv.Key).Append(':').Append(kv.Value).Append(',');
            string sides = sb.ToString();
            if (!Equals(Link.Room(NowKey) ?? "", now) || !Equals(Link.Room(SidesKey) ?? "", sides)) PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable { { NowKey, now }, { SidesKey, sides } });
        }

        private static void HearOn()                     // everyone else: a game is on, and I am not in it
        {
            string now = On ?? "";
            if (now != toldNow) { toldNow = now; tellNow = Time.time + 6f; return; }
            if (tellNow <= 0f || Time.time < tellNow) return;
            tellNow = 0f;
            if (now.Length > 0 && (Sided || GymGame(now)) && !SidesNow().ContainsKey(PhotonNetwork.LocalPlayer.ActorNumber)) Plugin.Show($"{now} is on. To join it: menu, Play, Go in");
        }

        internal static string TeamsText()
        {
            string now = On;
            if (!PhotonNetwork.InRoom) return "You are not in a server. Games are played in one.";
            if (now == null) return "No game is on right now. The host starts them.";
            var d = SidesNow();
            if (now == Town) return $"<b>{now}</b> is on. " + Shigan.Status();
            if (!Sided) return $"<b>{now}</b> is on." + (d.Count > 0 && GymGame(now) ? " In it: " + Names_(d, -1) : " Everyone with the mod is in it.");
            return $"<b>{now}</b> is on.\n<color=#FF6B60>Red:</color> {Names_(d, 0)}\n<color=#6BA8FF>Blue:</color> {Names_(d, 1)}";
        }

        private static string Names_(Dictionary<int, int> d, int side)
        {
            var l = new List<string>();
            foreach (var kv in d) if ((side < 0 || kv.Value == side) && PhotonNetwork.CurrentRoom.GetPlayer(kv.Key) != null) l.Add(kv.Key == PhotonNetwork.LocalPlayer.ActorNumber ? "<b>you</b>" : Name(kv.Key));
            return l.Count > 0 ? string.Join(", ", l.ToArray()) : "nobody yet";
        }

        internal static string PickText => MyPick == 0 ? "Red" : MyPick == 1 ? "Blue" : "Any team";

        /// <summary>From the menu: this is my team now, and in the game that is on.</summary>
        internal static void Choose(int side)
        {
            MyPick = side;
            if (!PhotonNetwork.InRoom) { Plugin.Say("You are in no server. " + PickText + " counts in the next game"); return; }
            Link.Publish(TeamPick, side);
            if (On == null) { Plugin.Say(side < 0 ? "The host puts you in a team" : $"You play for {PickText} in the next game with teams"); return; }
            if (Host) Join(PhotonNetwork.LocalPlayer, side); else if (PhotonNetwork.MasterClient != null) Link.SendOwnTo(PhotonNetwork.MasterClient.ActorNumber, "jointeam", side);
        }

        private static void Answer(PunPlayer to, string text) { if (to.IsLocal) Plugin.Say(text); else Link.SendOwnTo(to.ActorNumber, "joined", text); }

        /// <summary>Host: this player wants into the game that is on. Side -1 = the smaller team.</summary>
        private static void Join(PunPlayer p, int side)
        {
            int a = p.ActorNumber;
            if (running == null) { Answer(p, "No game is on. You are in when the next one starts"); return; }
            if (!PlayerGame) { Answer(p, running + ": everyone in the server is in it"); return; }
            if (running == Tag || running == Hide || running == Fight || running == Race || running == Town) { Answer(p, running + ": you are in it already"); return; }
            if (running == Potato || running == Lava || running == Royal || running == Bowl) { Answer(p, running + ": you are in when the next one starts"); return; }
            var n = new int[2];
            foreach (var kv in team) if (kv.Key != a && PhotonNetwork.CurrentRoom.GetPlayer(kv.Key) != null) n[kv.Value == 0 ? 0 : 1]++;
            bool had = team.TryGetValue(a, out int old);
            if (Array.IndexOf(sided, running) < 0) side = running == Gunner ? n[0] <= n[1] ? 0 : 1 : had ? old : 0;      // prop hunt: whoever comes later seeks
            else if (side < 0) side = had ? old : n[0] <= n[1] ? 0 : 1;
            else if ((!had || old != side) && n[side] > n[1 - side]) { Answer(p, side == 0 ? "Red has more players already. Blue needs you" : "Blue has more players already. Red needs you"); return; }
            if (!had || old != side)
            {
                team[a] = side;
                if (running == Guns || running == Gunner || running == Props || running == Flags && Ctf.Guns.Value) Paintball.Join(a, side);
                if (running == Flags) Ctf.Join(a, side);
                if (running == Ball) Dodge.Join(a, side);
                if (SportOf(running) > 0) NewGames.SportJoin(a, side);
                if (running == Teams) Publish();
                Link.Announce(Array.IndexOf(sided, running) >= 0 ? $"{Name(a)} plays for {(side == 0 ? "Red" : "Blue")} now" : $"{Name(a)} joins the game");
            }
            if (UsesGym) Gym.SpotFor(a, side, n[side]);
            else Answer(p, "You are in: " + running);
        }

        /// <summary>The teams for a new game: what everyone chose, and the others where somebody is missing. Never all in one team.</summary>
        private static int[] Sides(List<PunPlayer> l)
        {
            var side = new int[l.Count];
            var n = new int[2];
            for (int i = 0; i < side.Length; i++) { side[i] = l[i].IsLocal ? MyPick : l[i].CustomProperties != null && l[i].CustomProperties.ContainsKey(TeamPick) && l[i].CustomProperties[TeamPick] is int t && (t == 0 || t == 1) ? t : -1; if (side[i] >= 0) n[side[i]]++; }
            for (int i = 0; i < side.Length; i++) if (side[i] < 0) { side[i] = n[0] <= n[1] ? 0 : 1; n[side[i]]++; }
            for (int i = side.Length - 1; i >= 0 && Mathf.Abs(n[0] - n[1]) > 2 || i >= 0 && side.Length > 1 && (n[0] == 0 || n[1] == 0); i--)
            {
                int big = n[0] > n[1] ? 0 : 1;
                if (side[i] != big) continue;
                side[i] = 1 - big; n[big]--; n[1 - big]++;
            }
            return side;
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

        /// <summary>Everyone's avatar.</summary>
        internal static NetworkAssign[] People()
        {
            return Lists.Of<NetworkAssign>(1f);
        }

        internal static bool HeadOf(int actor, out Vector3 head)
        {
            head = Vector3.zero;
            foreach (var na in People()) if (na != null && na.photonView != null && na.photonView.OwnerActorNr == actor && Link.Head(na, out head)) return true;
            return false;
        }

        private static void Add(int actor, int n) { score.TryGetValue(actor, out int s); score[actor] = s + n; }

        /// <summary>Blade fights: a loser said who beat them.</summary>
        internal static void Down(int winner, int loser) { if (running == Fight || running == Teams) Add(winner, 1); else if (running == Royal) RoyaleOut(loser); }

        private static string Scores()
        {
            if (running == Flags) return Ctf.Status();
            if (Fights(running)) return Dungeon.Status();
            if (running == Props) return $"{Paintball.Hiding} still hide";
            if (running == Bowl) return NewGames.BowlStatus();
            if (running == Park || running == Town) return "";
            if (running == Potato || running == Lava || running == Royal) return alive.Count == 1 ? "1 player left" : alive.Count + " players left";
            if (running == Ball || running == Guns || SportOf(running) > 0) return $"Red {caps[0]} - Blue {caps[1]}";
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
            if (hiding == 0) { RewardOne(firstSeeker); Stop("Everyone was found. Seekers win"); }
        }

        /// <summary>The team that is ahead: 0 red, 1 blue, -1 nobody or not a team game.</summary>
        // ---- the games of 1.27 ----

        private static void RewardOne(int actor)
        {
            if (actor == PhotonNetwork.LocalPlayer.ActorNumber) IWon();
            else if (PhotonNetwork.CurrentRoom.GetPlayer(actor) != null) Link.SendOwnTo(actor, "gamewon");
        }

        private static int BestPlayer()
        {
            int best = 0, most = 0;
            foreach (var kv in score) if (kv.Value > most) { most = kv.Value; best = kv.Key; }
            return best;
        }

        private static void LastOne()
        {
            if (alive.Count == 1) { int who = alive[0]; RewardOne(who); Stop($"{Name(who)} wins"); }
            else Stop("Nobody is left");
        }

        private static void HillTick(Dictionary<int, Vector3> at)
        {
            if (!Gym.Here || Gym.Kind != "colosseum") { Stop("The colosseum was closed"); return; }
            Vector3 c = Gym.Place;
            int count = 0, who = 0;
            foreach (var kv in at)
            {
                Vector3 p = kv.Value - c;
                if (p.x * p.x + p.z * p.z > 5.2f * 5.2f || p.y > 4.5f || p.y < 0f) continue;
                count++;
                who = kv.Key;
            }
            if (count != 1) return;
            Add(who, 1);
            int has = score[who], goal = HillPoints.Value;
            Gym.Score(has, goal);
            if (has >= goal) { RewardOne(who); Stop($"{Name(who)} is king of the hill"); }
            else if (has % 10 == 0) Link.Announce($"{Name(who)} has {has} of {goal}");
        }

        private static void PotatoTick(Dictionary<int, Vector3> at)
        {
            alive.RemoveAll(a => PhotonNetwork.CurrentRoom.GetPlayer(a) == null);
            if (alive.Count < 2) { LastOne(); return; }
            if (!alive.Contains(it)) { it = alive[Random.Range(0, alive.Count)]; Link.Announce($"{Name(it)} holds the bomb now"); }
            if (Time.time > fuse)
            {
                string old = Name(it);
                if (at.TryGetValue(it, out var place)) { Link.SendOwn("spearhit", place, 7f, -1); Link.Boom(place, 7f); }
                alive.Remove(it);
                if (alive.Count < 2) { Link.Announce($"BOOM! {old} is out"); LastOne(); return; }
                it = alive[Random.Range(0, alive.Count)];
                fuse = Time.time + Random.Range(14f, 24f);
                safeUntil = Time.time + 3f;
                Link.Announce($"BOOM! {old} is out. {Name(it)} holds the next bomb");
                return;
            }
            if (Time.time < safeUntil || !at.TryGetValue(it, out var me)) return;
            foreach (int a in alive)
            {
                if (a == it || !at.TryGetValue(a, out var o) || Vector3.Distance(me, o) > Touch) continue;
                it = a;
                safeUntil = Time.time + 1.5f;
                Link.Announce($"{Name(it)} has the bomb!");
                return;
            }
        }

        /// <summary>Host: a titan kill by this player.</summary>
        private static void RaceKill(int actor)
        {
            if (running != Race) return;
            Add(actor, 1);
            int has = score[actor], goal = KillGoal.Value;
            if (has < goal) { Link.Announce($"{Name(actor)}: {has} of {goal} kills"); return; }
            RewardOne(actor);
            Stop($"{Name(actor)} wins the kill race");
        }

        private static void LavaTick()
        {
            alive.RemoveAll(a => PhotonNetwork.CurrentRoom.GetPlayer(a) == null);
            if (fuse > 0f && Time.time > fuse)
            {
                fuse = 0f;
                PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable { { LavaKey, 1 } });
                Link.Announce("The floor is lava! Stay in the air");
            }
            if (alive.Count < 2) LastOne();
        }

        /// <summary>Host: this player touched the floor.</summary>
        private static void LavaGone(int actor)
        {
            if (running != Lava || fuse > 0f || !alive.Remove(actor)) return;
            if (alive.Count > 1) Link.Announce($"{Name(actor)} touched the lava! {alive.Count} left");
            else { Link.Announce($"{Name(actor)} touched the lava!"); LastOne(); }
        }

        /// <summary>My own kill of a titan: the host counts it in a kill race.</summary>
        internal static void MyKill()
        {
            if (killGoal <= 0 || !PhotonNetwork.InRoom) return;
            if (Host) RaceKill(PhotonNetwork.LocalPlayer.ActorNumber); else Link.SendOwn("gamekill");
        }

        /// <summary>Every frame: the dungeon for the host, and the rules that every player's own game looks after.</summary>
        internal static void Tick()
        {
            Shigan.Tick();
            if (!PhotonNetwork.InRoom) { lava = false; killGoal = 0; return; }
            if (running != null && Fights(running) && Host && !Dungeon.HostTick(Mathf.Min(Time.deltaTime, 0.1f))) Stop(running == Crawl ? "The dungeon is over" : "The game is over");
            if (Time.time > nextRules)
            {
                nextRules = Time.time + 0.5f;
                killGoal = Link.Room(KillsKey) is int goal ? goal : 0;
                lava = Link.Room(LavaKey) is int hot && hot == 1;
                if (lava && !lavaWas) { lavaOut = lavaLeft = false; grounded = lavaFrom = 0f; }
                lavaWas = lava;
            }
            if (!lava || lavaOut) return;
            if (Gym.Inside)                                  // the lava can't reach him in there: out on the map with him, and once a few seconds to get up
            {
                Gym.Leave();
                if (!lavaLeft) { lavaLeft = true; lavaFrom = Time.time + 8f; }
                Plugin.Show("The lava is on the map. Get in the air!");
                return;
            }
            if (Time.time < lavaFrom) { grounded = 0f; return; }
            var pm = PlayerManager.instance;                 // the floor is lava: a moment on the ground and I am out
            var body = pm != null && pm.player != null ? pm.player.GetComponent<CharacterController>() : null;
            bool down = StaticVariables.killed || StaticVariables.grabbed;
            if (!down && (body == null || !body.isGrounded)) { grounded = 0f; return; }
            if (grounded <= 0f) grounded = Time.time;
            if (!down && Time.time - grounded < 1.2f) return;
            lavaOut = true;
            Plugin.Show("You touched the lava. You are out!");
            if (Host) LavaGone(PhotonNetwork.LocalPlayer.ActorNumber); else Link.SendOwn("lavaout");
        }

        /// <summary>True if the message was one of these.</summary>
        internal static bool Message(PunPlayer from, string what, object[] d)
        {
            if (Shigan.Message(from, what, d)) return true;
            if (what == "jointeam") { if (Host && d.Length > 1 && d[1] is int side && side >= -1 && side <= 1 && Link.Ready(from, "jointeam", 1f)) Join(from, side); return true; }
            if (what == "joined") { if (from.IsMasterClient && d.Length > 1 && d[1] is string text && Link.Ready(from, "joined", 0.5f)) { text = Plugin.Clean(text); Plugin.Say(text.Length > 90 ? text.Substring(0, 90) : text); } return true; }
            if (what == "gamekill") { if (Host && Link.Few(from, "gamekill", 6, 1.8f)) RaceKill(from.ActorNumber); return true; }
            if (what == "lavaout") { if (Host && Link.Ready(from, "lavaout", 2f)) LavaGone(from.ActorNumber); return true; }
            return false;
        }

        private static int Leader()
        {
            int r = caps[0], b = caps[1];
            if (running == Teams) foreach (var kv in score) if (team.TryGetValue(kv.Key, out int t)) { if (t == 0) r += kv.Value; else b += kv.Value; }
            return r == b ? -1 : r > b ? 0 : 1;
        }

        /// <summary>Coins and XP for everyone on the team that won. Each player's own DoggoLeveling adds them. Call it before Stop.</summary>
        private static void Reward(int side)
        {
            if (running != null && Solo(running))
            {
                if (running == Lava) foreach (int a in alive) RewardOne(a);
                else if (running != Potato && BestPlayer() != 0) RewardOne(BestPlayer());
                return;
            }
            if (side < 0) return;
            foreach (var kv in team)
            {
                if (kv.Value != side) continue;
                if (kv.Key == PhotonNetwork.LocalPlayer.ActorNumber) IWon();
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

        // ---- the games of 1.33: NewGames.cs and Paintball.cs say what happened ----

        private static int lastCourse;

        /// <summary>Football and volleyball. False = that was the last point.</summary>
        internal static bool SportPoint(int side, string what)
        {
            if (!Host || running != Football && running != Volley) return false;
            string name = side == 0 ? "Red" : "Blue";
            caps[side]++;
            Gym.Score(caps[0], caps[1]);
            if (caps[side] < (running == Volley ? 11 : 5)) { Link.Announce($"{what} {name}!  Red {caps[0]} - Blue {caps[1]}"); return true; }
            if (team.Count > 1) Reward(side);
            Stop(name + " wins");
            return false;
        }

        internal static void SportWon(int actor, int points)
        {
            if (running != Bowl) return;
            if (team.Count > 1) RewardOne(actor);
            Stop($"{Name(actor)} wins with {points} points");
        }

        internal static void ParkWon(int actor, float seconds)
        {
            if (running != Park) return;
            if (team.Count > 1) RewardOne(actor);
            Stop($"{Name(actor)} wins the parkour race in {seconds:0.00} s");
        }

        internal static void GunPoint(int by, int hit, int level, int goal)
        {
            if (running != Gunner) return;
            Add(by, 1);
            if (level < goal) { Link.Announce($"{Name(by)} hit {Name(hit)}: {level} of {goal}"); return; }
            RewardOne(by);
            Stop($"{Name(by)} wins the gun game");
        }

        internal static void PropFound(int hit, int by)
        {
            if (running != Props) return;
            Add(by, 1);
            int left = Paintball.Hiding;
            Link.Announce($"{Name(by)} found {Name(hit)}! {left} still hide");
            if (left > 0) return;
            foreach (var kv in team) if (kv.Value == 0) RewardOne(kv.Key);      // those who sought from the beginning
            Stop("Everyone was found. The seekers win");
        }

        /// <summary>Host: this player is out of the battle royale.</summary>
        internal static void RoyaleOut(int actor)
        {
            if (running != Royal || !alive.Remove(actor)) return;
            if (alive.Count > 1) Link.Announce($"{Name(actor)} is out! {alive.Count} left"); else LastOne();
        }

        private static string flagsText;

        // ---- the pay for a game: by the minute, for everyone in it, and twice as much for who wins. The numbers are in Worth.cs ----

        private static string playing;                   // the game I am paid for
        private static float played, lastLook, overAt = -100f, overFor;

        private static bool InIt(string game)
        {
            if (!Link.Playing(PhotonNetwork.LocalPlayer)) return false;
            if (game == Town) return Shigan.On;              // alone too
            if (Array.IndexOf(sided, game) < 0 && !GymGame(game)) return Players(false).Count > 1;      // these are for everyone in the server
            var d = SidesNow();
            return d.Count > 1 && d.ContainsKey(PhotonNetwork.LocalPlayer.ActorNumber);
        }

        /// <summary>Twice a second, for everyone: how long I am in the game that is on. The titan games pay by the titan, the dungeon and the waves by the room.</summary>
        private static void Clock()
        {
            float now = Time.unscaledTime, dt = Mathf.Min(now - lastLook, 2f);
            lastLook = now;
            string on = On;
            if (on != null && (Array.IndexOf(Names, on) < 5 || Fights(on))) on = null;
            if (on == playing) { if (on != null && InIt(on)) played += dt; return; }
            if (playing != null) { overAt = now; overFor = played; Progress.PlayedGame(played); }
            playing = on;
            played = 0f;
        }

        /// <summary>From the host: I won. It can come a moment after the end, which has paid me already.</summary>
        internal static void IWon()
        {
            bool after = playing == null && Time.unscaledTime - overAt < 5f;
            if (after) overAt = -100f;
            Progress.WonGame(after ? overFor : played, after);
            played = 0f;
        }
    }
}
